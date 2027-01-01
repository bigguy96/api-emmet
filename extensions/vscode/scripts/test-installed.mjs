
import assert from 'node:assert/strict';
import { digestList } from './publication.mjs';
import { archiveFiles } from './archive-files.mjs';
import { execFile } from 'node:child_process';
import { access, copyFile, mkdir, mkdtemp, readFile, readdir, rm, writeFile } from 'node:fs/promises';
import { existsSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { parseArgs, promisify } from 'node:util';

const execute = promisify(execFile);
const extension = resolve(import.meta.dirname, '..');
const repository = resolve(extension, '../..');
const { values } = parseArgs({ options: { vsix: { type: 'string' }, previous: { type: 'string' } } });
const executable = process.env.VS_CODE_EXECUTABLE;
assert.ok(process.platform === 'win32' && process.arch === 'x64' && executable && values.vsix,
  'Set VS_CODE_EXECUTABLE and pass --vsix <Windows x64 package>.');
const vsix = resolve(process.env.INIT_CWD ?? process.cwd(), values.vsix);
await access(vsix);
const codeRoot = dirname(executable);
const candidates = [codeRoot, ...(await readdir(codeRoot, { withFileTypes: true }))
  .filter(entry => entry.isDirectory()).map(entry => join(codeRoot, entry.name))];
const cli = process.env.VS_CODE_CLI_JS ?? candidates.map(dir => join(dir, 'resources', 'app', 'out', 'cli.js')).find(existsSync);
assert.ok(cli, 'Set VS_CODE_CLI_JS to the CLI JavaScript for this VS Code installation.');
const { startSample } = await import('../out/test/live-sample.js');
const isolated = await mkdtemp(join(tmpdir(), 'API Emmet Ω local distribution portability checks '));
const workspace = join(isolated, 'workspace');
const extensions = join(isolated, 'extensions');
const driver = join(isolated, 'driver');
const identity = 'api-emmet.api-emmet';
const windows = process.env.SystemRoot;
assert.ok(windows, 'SystemRoot is required to validate Windows process cleanup.');
const powershell = join(windows, 'System32', 'WindowsPowerShell', 'v1.0', 'powershell.exe');
const cleanupCommand = '(Get-Process -Name ApiEmmet.Server -ErrorAction SilentlyContinue | ' +
  'Where-Object Path -eq $env:API_EMMET_INSTALLED_BACKEND).Id';
const runtimePath = [join(windows, 'System32'), windows].join(';');
let installed = false;
try {
  for (const dir of [join(workspace, '.vscode'), extensions, driver]) {
    await mkdir(dir, { recursive: true });
  }
  const sample = await startSample();
  try {
    await writeFile(join(workspace, 'sample.json'), sample.spec);
  } finally {
    await sample.stop();
  }
  const transfers = await startSample('transfers');
  try {
    await writeFile(join(workspace, 'transfers.json'), transfers.spec);
  } finally {
    await transfers.stop();
  }
  await copyFile(join(repository, 'tests', 'ApiEmmet.UnitTests', 'Fixtures', 'Compatibility', 'archive.yaml'),
    join(workspace, 'archive.yaml'));
  await copyFile(join(repository, 'tests', 'ApiEmmet.UnitTests', 'Fixtures', 'Authentication.yaml'),
    join(workspace, 'authentication.yaml'));
  await writeFile(join(workspace, '.vscode', 'settings.json'), JSON.stringify({
    'apiEmmet.specifications': [{ alias: 'sample', path: 'sample.json' }, { alias: 'archive', path: 'archive.yaml' }]
  }));
  await writeFile(join(driver, 'package.json'), JSON.stringify({
    name: 'api-emmet-install-test', publisher: 'local-test', version: '0.0.0', private: true, engines: { vscode: '*' }
  }));
  await copyFile(join(import.meta.dirname, 'installed-host.cjs'), join(driver, 'host.cjs'));
  const trustedProfile = await profile('trusted');
  const settings = join(trustedProfile, 'User', 'settings.json');
  const pack = join(workspace, 'user pack');
  await mkdir(pack);
  await writeFile(join(pack, 'user.sbn'), 'keep');
  const before = await readFile(settings, 'utf8');
  if (values.previous) {
    await codeCli(trustedProfile, '--install-extension', resolve(process.env.INIT_CWD ?? process.cwd(), values.previous));
    installed = true;
    assert.match(await codeCli(trustedProfile, '--list-extensions'), /^api-emmet\.api-emmet$/mu);
    const broken = join(isolated, 'truncated.vsix');
    await writeFile(broken, (await readFile(vsix)).subarray(0, 1024));
    await assert.rejects(codeCli(trustedProfile, '--install-extension', broken, '--force'));
    assert.match(await codeCli(trustedProfile, '--list-extensions'), /^api-emmet\.api-emmet$/mu);
  }
  await codeCli(trustedProfile, '--install-extension', vsix, '--force');
  installed = true;
  const files = await archiveFiles(vsix);
  const expected = Object.entries(files).filter(([name]) => name.startsWith('extension/backend/'))
    .map(([name, hash]) => hash + ' ' + name.slice('extension/backend/'.length)).sort().join('\n');
  async function checkInstalled() {
    const registry = JSON.parse(await readFile(join(extensions, 'extensions.json'), 'utf8'));
    const entries = registry.filter(item => item.identifier.id === identity);
    assert.equal(entries.length, 1);
    const folder = join(extensions, entries[0].relativeLocation);
    assert.equal(await digestList(join(folder, 'backend')), expected);
    assert.match(await readFile(join(folder, 'readme.md'), 'utf8'), /Internal Windows x64 candidate/u);
  }
  await checkInstalled();
  const registry = await codeCli(trustedProfile, '--list-extensions', '--show-versions');
  assert.match(registry, /^api-emmet\.api-emmet@0\.1\.0$/mu);
  for (const mode of ['trusted', 'restricted']) {
    if (mode === 'restricted') {
      const owned = await digestList(workspace);
      await codeCli(trustedProfile, '--uninstall-extension', identity);
      installed = false;
      assert.doesNotMatch(await codeCli(trustedProfile, '--list-extensions'), /^api-emmet\.api-emmet$/mu);
      assert.equal(await digestList(workspace), owned);
      assert.equal(await readFile(settings, 'utf8'), before);
      await codeCli(trustedProfile, '--install-extension', vsix);
      installed = true;
      await checkInstalled();
      console.log('Workspace files and user settings preserved across removal. Reinstalled payload verified.');
    }
    const userData = mode === 'trusted' ? trustedProfile : await profile(mode);
    const result = join(isolated, mode + '.json');
    const environment = {
      ...process.env, API_EMMET_INSTALL_MODE: mode, API_EMMET_INSTALL_ROOT: extensions,
      API_EMMET_INSTALL_RESULT: result, API_EMMET_INSTALL_POWERSHELL: powershell, API_EMMET_INSTALL_PID_QUERY: cleanupCommand,
      DOTNET_ROOT: join(isolated, 'no-dotnet'), DOTNET_ROOT_X64: join(isolated, 'no-dotnet')
    };
    for (const key of Object.keys(environment)) {
      if (key.toLowerCase() === 'path' || key === 'ELECTRON_RUN_AS_NODE') {
        delete environment[key];
      }
    }
    environment.Path = runtimePath;
    try {
      await execute(executable, [
        workspace, '--extensionDevelopmentPath=' + driver, '--extensionTestsPath=' + join(driver, 'host.cjs'),
        '--user-data-dir=' + userData, '--extensions-dir=' + extensions, '--skip-welcome', '--skip-release-notes',
        ...(mode === 'trusted' ? ['--disable-workspace-trust'] : [])
      ], { cwd: workspace, env: environment, timeout: 150_000, maxBuffer: 8 * 1024 * 1024, windowsHide: true });
    } catch (error) {
      console.error((error.stdout ?? '').split(/\r?\n/u).slice(-30).join('\n'));
      console.error((error.stderr ?? '').split(/\r?\n/u).slice(-10).join('\n'));
      throw new Error('Installed VS Code host failed in ' + mode + ' mode.', { cause: error.code });
    }
    const observed = JSON.parse(await readFile(result, 'utf8'));
    assert.equal(observed.mode, mode);
    await checkInstalled();
    const { stdout } = await execute(powershell, ['-NoProfile', '-Command', cleanupCommand],
      { env: { ...process.env, API_EMMET_INSTALLED_BACKEND: observed.backend }, windowsHide: true });
    assert.equal(stdout.trim(), '', 'Installed backend process remained after editor exit');
    console.log('Installed ' + mode + ': ' + observed.checks.join(', '));
  }
  await codeCli(trustedProfile, '--uninstall-extension', identity);
  installed = false;
  assert.doesNotMatch(await codeCli(trustedProfile, '--list-extensions'), /^api-emmet\.api-emmet$/mu);
  console.log('Isolated uninstall and backend process cleanup passed.');
} finally {
  if (installed) {
    await codeCli(join(isolated, 'trusted'), '--uninstall-extension', identity).catch(() => undefined);
  }
  await rm(isolated, { recursive: true, force: true, maxRetries: 5, retryDelay: 250 });
}

async function codeCli(userData, ...args) {
  const { stdout } = await execute(executable, [cli, ...args, '--user-data-dir', userData, '--extensions-dir', extensions],
    { cwd: workspace, env: { ...process.env, ELECTRON_RUN_AS_NODE: '1' }, timeout: 90_000, windowsHide: true });
  return stdout;
}

async function profile(mode) {
  const userData = join(isolated, mode);
  await mkdir(join(userData, 'User'), { recursive: true });
  await writeFile(join(userData, 'User', 'settings.json'), JSON.stringify({
    'telemetry.telemetryLevel': 'off', 'update.mode': 'none', 'extensions.autoCheckUpdates': false,
    'security.workspace.trust.startupPrompt': 'never', 'security.workspace.trust.banner': 'never',
    'editor.wordBasedSuggestions': 'off', 'chat.disableAIFeatures': true
  }));
  return userData;
}
