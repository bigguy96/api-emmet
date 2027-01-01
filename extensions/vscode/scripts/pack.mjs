
import { spawnSync } from 'node:child_process';
import { existsSync } from 'node:fs';
import { chmod, copyFile, cp, mkdir, mkdtemp, readFile, rename, rm, writeFile } from 'node:fs/promises';
import { join, resolve } from 'node:path';
import { parseArgs } from 'node:util';
import { collectNotices } from './notices.mjs';

const extension = resolve(import.meta.dirname, '..');
const root = resolve(extension, '../..');
const output = join(root, 'artifacts', 'vsix');
const targetMap = JSON.parse(await readFile(join(import.meta.dirname, 'targets.json'), 'utf8'));
const { values } = parseArgs({
  options: { target: { type: 'string' }, 'skip-tests': { type: 'boolean' }, canonical: { type: 'boolean' } }
});
const name = values.target;
const target = Object.hasOwn(targetMap, name) ? targetMap[name] : undefined;
if (!target) {
  throw new Error('Choose one --target from ' + Object.keys(targetMap).join(', '));
}
if (process.platform !== target.platform) {
  throw new Error('Package this target on ' + target.platform + ' so the app host and archive use native permissions.');
}
const npm = process.env.npm_execpath;
if (!npm) {
  throw new Error('Start this script with npm run package -- --target ' + name);
}

function run(command, args, cwd) {
  const child = spawnSync(command, args, { cwd, shell: false, stdio: 'inherit', windowsHide: true });
  if (child.status !== 0) {
    throw new Error(command + ' failed with ' + (child.error?.message ?? child.status));
  }
}

run(process.execPath, [npm, 'ci', '--ignore-scripts', '--no-fund'], extension);
if (!values['skip-tests']) {
  run('dotnet', ['clean', 'ApiEmmet.sln', '--tl:off', '-m:1'], root);
  run('dotnet', ['build', 'ApiEmmet.sln', '--disable-build-servers', '--tl:off', '-m:1'], root);
  run('dotnet', ['test', 'ApiEmmet.sln', '--no-build', '--no-restore', '--disable-build-servers', '--tl:off', '-m:1'], root);
  run(process.execPath, [npm, 'test'], extension);
} else {
  run(process.execPath, [npm, 'run', 'build'], extension);
}
run(process.execPath, [npm, 'run', 'lint'], extension);

await mkdir(output, { recursive: true });
const scratch = await mkdtemp(join(output, 'stage-'));
try {
  const stage = join(scratch, 'extension');
  const backend = join(stage, 'backend');
  const build = join(scratch, 'build');
  await mkdir(backend, { recursive: true });
  for (const file of ['package.json', 'package-lock.json', '.vscodeignore', 'README.md']) {
    await copyFile(join(extension, file), join(stage, file));
  }
  await copyFile(join(root, 'CHANGELOG.md'), join(stage, 'CHANGELOG.md'));
  const projectLicense = ['LICENSE', 'LICENSE.md', 'LICENSE.txt'].find(file => existsSync(join(root, file)));
  if (projectLicense) {
    await copyFile(join(root, projectLicense), join(stage, projectLicense));
  }
  await cp(join(extension, 'out', 'src'), join(stage, 'out', 'src'), { recursive: true });
  run(process.execPath, [npm, 'ci', '--omit=dev', '--ignore-scripts', '--no-fund'], stage);
  if (values.canonical) {
    if (name !== 'win32-x64') throw Error('Canonical stage requires win32-x64');
    const { copyPublication } = await import('./publication.mjs');
    await copyPublication(join(root, 'artifacts', 'visualstudio'), stage);
  } else {
    run('dotnet', [
      'publish', 'src/ApiEmmet.Server/ApiEmmet.Server.csproj', '-c', 'Release', '-r', target.rid,
      '--artifacts-path', build, '-p:PathMap=' + build + '=/_/build',
      '--self-contained', 'true', '-p:PublishSingleFile=false', '-p:PublishTrimmed=false',
      '-p:DebugType=None', '-p:DebugSymbols=false', '--disable-build-servers', '--tl:off', '-m:1', '-o', backend
    ], root);
    if (target.platform !== 'win32') {
      await chmod(join(backend, target.executable), 0o755);
    }
    await collectNotices(build, stage, target);
  }
  const manifest = JSON.parse(await readFile(join(stage, 'package.json'), 'utf8'));
  delete manifest.devDependencies;
  delete manifest.scripts;
  delete manifest.overrides;
  delete manifest.engines.node;
  await writeFile(join(stage, 'package.json'), JSON.stringify(manifest, null, 2) + '\n');
  const fileName = manifest.name + '-' + manifest.version + '-' + name + '.vsix';
  const temporaryPackage = join(scratch, fileName);
  const vsce = join(extension, 'node_modules', '@vscode', 'vsce', 'vsce');
  run(process.execPath, [vsce, 'package', '--target', name, '--out', temporaryPackage,
    ...(projectLicense ? [] : ['--skip-license'])], stage);
  const { verifyVsix } = await import('./verify-vsix.mjs');
  await verifyVsix(temporaryPackage, name, target);
  const file = join(output, fileName);
  await rename(temporaryPackage, file);
  console.log('Package ready at ' + file);
} finally {
  await rm(scratch, { recursive: true, force: true, maxRetries: 4, retryDelay: 200 });
}
