
import { copyFile, mkdir, readFile, readdir, writeFile } from 'node:fs/promises';
import { join } from 'node:path';

const vendor = new URL('./licenses/', import.meta.url);

// These packages declare a license in NuGet but omit the license text from their archive.
const upstreamLicenses = {
  'messagepack/2.5.307': 'messagepack',
  'messagepack.annotations/2.5.307': 'messagepack',
  'microsoft.net.stringtools/17.6.3': 'stringtools',
  'microsoft.openapi/3.11.1': 'openapi',
  'microsoft.openapi.yamlreader/3.11.1': 'openapi',
  'microsoft.visualstudio.threading.only/18.7.23': 'threading',
  'microsoft.visualstudio.validation/17.13.22': 'validation',
  'nerdbank.messagepack/1.3.88': 'nerdbank-messagepack',
  'nerdbank.streams/2.13.16': 'nerdbank-streams',
  'polytype/1.4.1': 'polytype',
  'scriban/7.6.1': 'scriban',
  'sharpyaml/2.1.5': 'sharpyaml',
  'streamjsonrpc/2.26.150': 'streamjsonrpc'
};

export async function collectNotices(root, stage, target) {
  const output = join(stage, 'ThirdPartyNotices');
  await mkdir(output, { recursive: true });
  const deps = JSON.parse(await readFile(join(stage, 'backend', 'ApiEmmet.Server.deps.json'), 'utf8'));
  const assetsPath = join(root, 'src', 'ApiEmmet.Server', 'obj', 'project.assets.json');
  const folders = Object.keys(JSON.parse(await readFile(assetsPath, 'utf8')).packageFolders);
  const inventory = {};
  let runtimeIncluded = false;
  for (const [name, dependency] of Object.entries(deps.libraries)) {
    if (!['package', 'runtimepack'].includes(dependency.type)) {
      continue;
    }
    const key = (dependency.path ?? name.replace(/^runtimepack\./iu, '')).toLowerCase();
    if (!/^[a-z0-9.-]+\/[a-z0-9.+-]+$/u.test(key)) {
      throw new Error('Unexpected NuGet package key ' + key);
    }
    const packageDir = await findPackage(folders, key);
    const files = await readdir(packageDir, { withFileTypes: true });
    const license = files.find(file => file.isFile() && /^licen[cs]e(?:\.(?:txt|md))?$/iu.test(file.name));
    if (key.startsWith('microsoft.netcore.app.runtime.' + target.rid + '/')) {
      runtimeIncluded = true;
      if (!license || !files.some(file => /^third[- ]?party[- ]?notices\.txt$/iu.test(file.name))) {
        throw new Error('The runtime pack is missing licensing material.');
      }
    }
    const destination = join(output, key);
    await mkdir(destination, { recursive: true });
    const archiveFiles = [];
    if (license) {
      await copyFile(join(packageDir, license.name), join(destination, 'LICENSE.txt'));
    } else {
      const snapshot = upstreamLicenses[key];
      if (!snapshot) {
        throw new Error('Add an upstream license snapshot for ' + key + ' before packaging.');
      }
      await copyFile(new URL(snapshot + '.txt', vendor), join(destination, 'LICENSE.txt'));
    }
    archiveFiles.push(key + '/LICENSE.txt');
    for (const file of files.filter(item => item.isFile() &&
      /^(?:notice|third[- ]?party[- ]?notices)(?:\.(?:txt|md))?$/iu.test(item.name))) {
      const notice = file.name.includes('.') ? file.name : file.name + '.txt';
      await copyFile(join(packageDir, file.name), join(destination, notice));
      archiveFiles.push(key + '/' + notice);
    }
    inventory[name] = archiveFiles;
  }
  if (!runtimeIncluded) {
    throw new Error('The backend dependency inventory is missing the platform .NET runtime pack.');
  }
  await copyFile(new URL('sources.json', vendor), join(output, 'sources.json'));
  await writeFile(join(output, 'index.json'), JSON.stringify(inventory, null, 2) + '\n');
}

async function findPackage(folders, key) {
  for (const folder of folders) {
    const candidate = join(folder, key);
    try {
      await readdir(candidate);
      return candidate;
    } catch (error) {
      if (error.code !== 'ENOENT') {
        throw error;
      }
    }
  }
  throw new Error('Could not locate restored NuGet package ' + key);
}
