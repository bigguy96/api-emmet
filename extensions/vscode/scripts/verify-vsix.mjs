
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { createReadStream } from 'node:fs';
import { readFile, stat } from 'node:fs/promises';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import yauzl from 'yauzl';

const root = 'extension/';
const templates = ['csharp-inline.sbn', 'csharp-request.sbn', 'csharp-service.sbn',
  'Dto/class.sbn', 'Dto/enum.sbn', 'Dto/document.sbn', 'Dto/client.sbn', 'Request/headers.sbn', 'Request/credentials.sbn',
  'Transfer/request.sbn', 'Transfer/response.sbn', 'Transfer/support.sbn'];

export async function verifyVsix(path, name, target) {
  const archive = await new Promise((done, fail) =>
    yauzl.open(path, { lazyEntries: true, autoClose: false }, (error, zip) => error ? fail(error) : done(zip)));
  const entries = new Map();
  const paths = new Set();
  try {
    await new Promise((done, fail) => {
      archive.on('error', fail);
      archive.on('end', done);
      archive.on('entry', entry => {
        if (!entry.fileName.endsWith('/')) {
          const key = entry.fileName.toLowerCase();
          if (paths.has(key)) {
            fail(new Error('Duplicate ZIP entry ' + entry.fileName));
            return;
          }
          paths.add(key);
          entries.set(entry.fileName, entry);
        }
        archive.readEntry();
      });
      archive.readEntry();
    });
    for (const file of entries.keys()) {
      assert.ok(allowed(file), 'Unexpected packaged file ' + file);
    }
    const executable = root + 'backend/' + target.executable;
    for (const file of ['extension.vsixmanifest', '[Content_Types].xml', executable,
      ...['package.json', 'readme.md', 'changelog.md', 'out/src/extension.js', 'node_modules/vscode-jsonrpc/License.txt',
        'node_modules/vscode-jsonrpc/thirdpartynotices.txt', 'ThirdPartyNotices/index.json',
        'ThirdPartyNotices/sources.json', 'backend/ApiEmmet.Server.dll', 'backend/ApiEmmet.Server.deps.json',
        'backend/ApiEmmet.Server.runtimeconfig.json', 'backend/' + target.runtime,
        'backend/' + target.runtime.replace('coreclr', 'hostfxr'), 'backend/' + target.runtime.replace('coreclr', 'hostpolicy'),
        ...['CSharp', 'CSharp472'].flatMap(pack => [...templates, 'manifest.json'].map(file => 'backend/Templates/' + pack + '/' + file))].map(item => root + item)]) {
      assert.ok(entries.has(file), 'Missing packaged file ' + file);
    }
    if (target.platform !== 'win32') {
      assert.ok((entries.get(executable).externalFileAttributes >>> 16) & 0o111,
        'The packaged app host must be executable on Unix');
    }
    const read = async (file, maxBytes = 1_048_576) => {
      const entry = entries.get(file);
      assert.ok(entry && entry.uncompressedSize <= maxBytes, 'Missing or unexpectedly large file ' + file);
      const stream = await new Promise((done, fail) => archive.openReadStream(entry,
        (error, value) => error ? fail(error) : done(value)));
      const chunks = [];
      for await (const chunk of stream) {
        chunks.push(chunk);
      }
      return Buffer.concat(chunks).toString('utf8');
    };
    for (const assembly of ['ApiEmmet.Core.dll', 'ApiEmmet.Server.dll']) {
      const content = (await read(root + 'backend/' + assembly, 16 * 1024 * 1024)).replaceAll('\0', '');
      assert.ok(!/(?:[a-z]:[\\/]Users[\\/]|\/(?:home|Users)\/|ApiEmmet\.(?:Core|Server)\.pdb|HttpsFixture|API_EMMET_FIXTURE_PORT|SYNTHETIC_MARKER)/iu.test(content),
        'Development content in ' + assembly);
    }
    const vsix = await read('extension.vsixmanifest');
    assert.ok(vsix.includes('TargetPlatform="' + name + '"'), 'Incorrect VSIX target metadata');
    const manifest = JSON.parse(await read(root + 'package.json'));
    assert.equal(manifest.name, 'api-emmet');
    assert.equal(manifest.publisher, 'api-emmet');
    const source = JSON.parse(await readFile(new URL('../package.json', import.meta.url), 'utf8'));
    for (const key of ['version', 'activationEvents', 'capabilities', 'contributes']) {
      assert.deepEqual(manifest[key], source[key]);
    }
    assert.equal(manifest.engines.vscode, source.engines.vscode);
    for (const field of ['Id="' + manifest.name + '"', 'Publisher="' + manifest.publisher + '"', 'Version="' + manifest.version + '"']) {
      assert.ok(vsix.match(/<Identity\b[^>]*>/u)?.[0].includes(field), 'Incorrect VSIX identity');
    }
    assert.equal(manifest.main, './out/src/extension.js');
    const runtime = JSON.parse(await read(root + 'backend/ApiEmmet.Server.runtimeconfig.json')).runtimeOptions;
    assert.ok(runtime.includedFrameworks.some(item => item.name === 'Microsoft.NETCore.App' && /^10\./u.test(item.version)),
      'The package must include a self-contained .NET 10 runtime');
    const deps = JSON.parse(await read(root + 'backend/ApiEmmet.Server.deps.json'));
    assert.ok(deps.runtimeTarget.name.endsWith('/' + target.rid), 'Incorrect .NET runtime identifier');
    const notices = JSON.parse(await read(root + 'ThirdPartyNotices/index.json'));
    for (const [dependency, noticeFiles] of Object.entries(notices)) {
      assert.ok(noticeFiles.length > 0, 'Missing notices for ' + dependency);
      for (const file of noticeFiles) {
        assert.ok(entries.has(root + 'ThirdPartyNotices/' + file), 'Missing notice ' + file);
      }
    }
    assert.ok(Object.keys(notices).some(item => item.toLowerCase().includes('microsoft.netcore.app.runtime.' + target.rid)));
    for (const [dependency, item] of Object.entries(deps.libraries)) {
      if (item.type === 'package') {
        assert.ok(Object.hasOwn(notices, dependency), 'Missing package license inventory entry for ' + dependency);
      }
    }
  } finally {
    archive.close();
  }
  const hash = createHash('sha256');
  for await (const part of createReadStream(path)) {
    hash.update(part);
  }
  console.log(JSON.stringify({ target: name, entries: entries.size, bytes: (await stat(path)).size, sha256: hash.digest('hex') }));
}

function allowed(file) {
  if (['extension.vsixmanifest', '[Content_Types].xml'].includes(file)) {
    return true;
  }
  if (!file.startsWith(root) || /\.env(?:[./]|$)|\.(?:pdb|map|ts|cs|pem|key|pfx)$/iu.test(file)) {
    return false;
  }
  const name = file.slice(root.length);
  return /^(?:package\.json|README\.md|CHANGELOG\.md|LICENSE(?:\.(?:md|txt))?)$/iu.test(name) ||
    /^out\/src\/[\w-]+\.js$/u.test(name) ||
    /^node_modules\/vscode-jsonrpc\/(?:[\w./-]+\.js|package\.json|licen[cs]e(?:\.txt|\.md)?|thirdpartynotices\.txt)$/iu.test(name) ||
    /^ThirdPartyNotices\/[\w./-]+\.(?:txt|md|json)$/iu.test(name) ||
    /^backend\/(?:ApiEmmet\.Server(?:\.exe|\.deps\.json|\.runtimeconfig\.json)?|createdump(?:\.exe)?|[\w./+-]+\.(?:dll|dylib|so(?:\.\d+)*|dat)|Templates\/CSharp(?:472)?\/(?:manifest\.json|(?:(?:Dto|Request|Transfer)\/)?[\w-]+\.sbn))$/u.test(name);
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const [, , path, name] = process.argv;
  const targets = JSON.parse(await readFile(new URL('./targets.json', import.meta.url), 'utf8'));
  assert.ok(path && Object.hasOwn(targets, name), 'Usage: node verify-vsix.mjs <file> <target>');
  await verifyVsix(resolve(process.env.INIT_CWD ?? process.cwd(), path), name, targets[name]);
}
