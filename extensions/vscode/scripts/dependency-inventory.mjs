// Run after restore, from the repository root. Never include local cache paths.
import { readFile, readdir, writeFile, mkdir } from 'node:fs/promises';
import { join } from 'node:path';
import { publication } from './publication.mjs';

const json = async path => JSON.parse(await readFile(path, 'utf8'));
const stage = await publication('artifacts/visualstudio');
const notices = await json(join(stage, 'ThirdPartyNotices/index.json'));
const projects = {};
const packages = {};
for (const folder of ['src', 'tests', 'samples', 'extensions/visualstudio/src', 'extensions/visualstudio/tests', 'extensions/visualstudio/experiments']) {
  for (const sub of await readdir(folder, { withFileTypes: true })) {
    if (!sub.isDirectory()) continue;
    const path = folder + '/' + sub.name;
    if (!(await readdir(path)).some(file => file.endsWith('.csproj'))) continue;
    const assets = await json(path + '/obj/project.assets.json');
    const resolved = [];
    for (const [key, library] of Object.entries(assets.libraries)) {
      if (library.type !== 'package') continue;
      resolved.push(key);
      if (packages[key]) continue;
      const [id] = library.path.split('/');
      let license;
      for (const cache of Object.keys(assets.packageFolders)) {
        try {
          const xml = await readFile(join(cache, library.path, id + '.nuspec'), 'utf8');
          license = xml.match(/<license\b[^>]*>([^<]+)<\/license>/iu)?.[1];
          break;
        } catch (error) {
          if (error.code !== 'ENOENT') throw error;
        }
      }
      packages[key] = { sha512: library.sha512, license: license ?? 'unknown' };
    }
    projects[path] = { direct: assets.projectFileDependencyGroups, resolved };
  }
}
const npm = {};
const lock = await json('extensions/vscode/package-lock.json');
for (const [path, item] of Object.entries(lock.packages)) {
  if (path) npm[path] = [item.version, item.license ?? 'unknown', item.dev ? 'development' : 'runtime', item.integrity];
}
const components = [];
for (const key of Object.keys(notices)) {
  const [name, version] = key.replace(/^runtimepack\./u, '').split('/');
  const license = packages[key]?.license;
  components.push({ type: 'library', name, version, purl: 'pkg:nuget/' + name + '@' + version,
    ...(license && license !== 'unknown' ? { licenses: [{ license: { name: license } }] } : {}) });
}
const rpc = lock.packages['node_modules/vscode-jsonrpc'];
components.push({ type: 'library', name: 'vscode-jsonrpc', version: rpc.version, purl: 'pkg:npm/vscode-jsonrpc@' + rpc.version,
  licenses: [{ license: { name: rpc.license } }] });
for (const name of ['ApiEmmet.Core', 'ApiEmmet.Server', 'ApiEmmet.VisualStudio', 'api-emmet.api-emmet']) {
  components.push({ type: name === 'ApiEmmet.Core' ? 'library' : 'application', name,
    version: name === 'ApiEmmet.VisualStudio' ? '0.5.0' : name === 'api-emmet.api-emmet' ? '0.1.0' : '1.0.0' });
}
await mkdir('artifacts/distribution', { recursive: true });
for (const [name, data] of Object.entries({
  'release-dependencies': { projects, packages, npmDirect: lock.packages[''], npmColumns: ['version', 'license', 'scope', 'integrity'], npm },
  'release-runtime.cdx': { bomFormat: 'CycloneDX', specVersion: '1.5', version: 1, components }
})) {
  await writeFile('artifacts/distribution/' + name + '.json', JSON.stringify(data, null, 2) + '\n');
}
console.log(Object.keys(projects).length, Object.keys(packages).length, Object.keys(npm).length,
  Object.values(packages).filter(item => item.license === 'unknown').length);
