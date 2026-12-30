// Run before desktop MSBuild. Keep old stages out of the next package.
import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { mkdir, mkdtemp, readFile, readdir, writeFile } from 'node:fs/promises';
import { join, resolve } from 'node:path';
import { collectNotices } from '../../vscode/scripts/notices.mjs';

const root = resolve(import.meta.dirname, '../../..');
const output = join(root, 'artifacts/visualstudio');
await mkdir(output, { recursive: true });
const stage = await mkdtemp(join(output, 'stage-'));
const backend = join(stage, 'backend');
// Never reuse a developer Release assembly with a local CodeView path.
const build = await mkdtemp(join(output, 'build-'));
execFileSync('dotnet', ['publish', 'src/ApiEmmet.Server/ApiEmmet.Server.csproj', '-c', 'Release',
  '-r', 'win-x64', '--self-contained', 'true', '-p:PublishSingleFile=false', '-p:PublishTrimmed=false',
  '--artifacts-path', build, '-p:PathMap=' + build + '=/_/build',
  '-p:DebugType=None', '-p:DebugSymbols=false', '--tl:off', '-o', backend],
{ cwd: root, stdio: 'inherit', windowsHide: true });
await collectNotices(build, stage, { rid: 'win-x64' });
const inventory = [];
for (const entry of (await readdir(backend, { recursive: true, withFileTypes: true }))) {
  if (entry.isDirectory()) continue;
  const file = join(entry.parentPath, entry.name);
  const relative = file.slice(backend.length + 1).replaceAll('\\', '/');
  if (!entry.isFile() || !/^[\w./-]+\.(?:dll|exe|json|sbn|txt)$/i.test(relative)) throw Error(relative);
  const hash = createHash('sha256').update(await readFile(file)).digest('hex');
  inventory.push(hash + ' ' + relative);
}
await writeFile(join(stage, 'backend.sha256'), inventory.sort().join('\n'));
await writeFile(join(output, 'Stage.props'), '<Project><PropertyGroup><Stage>$(MSBuildThisFileDirectory)' +
  stage.slice(output.length + 1) + '\\</Stage></PropertyGroup></Project>\n');
console.log(stage);
