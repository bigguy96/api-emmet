// Run from a fresh checkout after both host verifiers. No installation or publication.
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { mkdir, readFile, writeFile, copyFile } from 'node:fs/promises';
import { join } from 'node:path';
import { archiveFiles, sha } from './archive-files.mjs';
import { digestList, publication } from './publication.mjs';

const command = (tool, ...args) => execFileSync(tool, args, { encoding: 'utf8' }).trim();
const json = async file => JSON.parse(await readFile(file, 'utf8'));
const output = 'artifacts/distribution';
const stage = await publication('artifacts/visualstudio');
const backend = await digestList(join(stage, 'backend'));
assert.equal(backend, await readFile(join(stage, 'backend.sha256'), 'utf8'));
const notices = await digestList(join(stage, 'ThirdPartyNotices'));
const lock = await json('extensions/vscode/package-lock.json');
const metadata = await json('extensions/vscode/package.json');
const revision = command('git', 'rev-parse', 'HEAD');
const changes = {};
for (const path of command('git', 'ls-files', '-m', '-o', '--exclude-standard', '-z').split('\0').filter(Boolean)) {
  changes[path] = sha(await readFile(path));
}
assert.equal(command('git', 'diff', '--cached', '--name-only'), '', 'Use an unstaged overlay or clean tree');
const source = { revision, overlaySha256: changes, npmLock: sha(await readFile('extensions/vscode/package-lock.json')) };
const toolchain = { system: 'Windows x64', configuration: 'Release', rid: 'win-x64', node: process.version,
  sdk: command('dotnet', '--version'), npm: process.env.NPM_VERSION, msbuild: process.env.MSBUILD_VERSION,
  vsce: lock.packages['node_modules/@vscode/vsce'].version };
assert.ok(toolchain.npm && toolchain.msbuild, 'Set NPM_VERSION and MSBUILD_VERSION');
const dependencies = await json(join(stage, 'ThirdPartyNotices/index.json'));
const artifacts = [];
await mkdir(output, { recursive: true });
for (const [folder, filename, id, version, prefix] of [
  ['visualstudio', 'ApiEmmet.VisualStudio-advanced-customization-win-x64.vsix',
    'ApiEmmet.VisualStudio.2BBC0FAD-3852-45BA-A71F-866D20C17615', '0.5.0', ''],
  ['vsix', 'api-emmet-' + metadata.version + '-win32-x64.vsix', 'api-emmet.api-emmet', metadata.version, 'extension/']
]) {
  const input = join('artifacts', folder, filename);
  const zipMetadata = [];
  const entries = await archiveFiles(input, zipMetadata);
  const inventory = dir => Object.entries(entries).filter(([key]) => key.startsWith(prefix + dir + '/'))
    .map(([key, value]) => value + ' ' + key.slice(prefix.length + dir.length + 1)).sort().join('\n');
  assert.equal(inventory('backend'), backend);
  assert.equal(inventory('ThirdPartyNotices'), notices);
  const bytes = await readFile(input);
  const path = output + '/' + filename;
  const sha256 = sha(bytes);
  const deps = Object.keys(dependencies);
  if (prefix) deps.push('vscode-jsonrpc/' + lock.packages['node_modules/vscode-jsonrpc'].version);
  artifacts.push({ path, id, version, platform: 'Windows x64', bytes: bytes.length, sha256,
    count: zipMetadata.length, backendSha256: sha(backend), dependencies: deps,
    entries: Object.fromEntries(Object.entries(entries).sort(([a], [b]) => a.localeCompare(b, 'en'))) });
  if (process.argv[2]) {
    const prior = [];
    const previous = await archiveFiles(join(process.argv[2], input), prior);
    console.log(id, 'changed entries', [...new Set([...Object.keys(previous), ...Object.keys(entries)])]
      .filter(key => previous[key] !== entries[key]), 'same order', prior.every(([key], i) => key === zipMetadata[i][0]),
      'different DOS times', prior.filter(([key, date, time]) => {
        const item = zipMetadata.find(([name]) => name === key);
        return item && (date !== item[1] || time !== item[2]);
      }).length);
  }
  await copyFile(input, path);
  assert.equal(sha(await readFile(path)), sha256);
  console.log(filename, sha256);
}
await writeFile(output + '/release-artifact-manifest.json', JSON.stringify({
  source, toolchain, backendFiles: backend.split('\n').length, backendSha256: sha(backend),
  templatePaths: backend.split('\n').map(line => line.slice(65)).filter(path => path.startsWith('Templates/')),
  notices: dependencies, artifacts
}, null, 2) + '\n');
