
import { spawn } from 'node:child_process';
import { copyFile, mkdir, mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';

async function main(): Promise<void> {
  const executable = process.env.VS_CODE_EXECUTABLE;
  if (!executable) {
    throw new Error('Set VS_CODE_EXECUTABLE to the installed VS Code application executable.');
  }
  const extension = resolve(__dirname, '../..');
  const root = resolve(extension, '../..');
  const directory = await mkdtemp(join(tmpdir(), 'api-emmet-vscode-host-'));
  try {
    const workspace = join(directory, 'workspace');
    const profile = join(directory, 'profile');
    const result = join(directory, 'result');
    await mkdir(join(workspace, '.vscode'), { recursive: true });
    await mkdir(join(profile, 'User'), { recursive: true });
    await copyFile(join(root, 'tests', 'ApiEmmet.UnitTests', 'Fixtures', 'SampleApi.openapi.json'),
      join(workspace, 'SampleApi.openapi.json'));
    await writeFile(join(workspace, '.vscode', 'settings.json'), JSON.stringify({
      'apiEmmet.specifications': [{ alias: 'weather', path: 'SampleApi.openapi.json' }],
      'apiEmmet.requestTimeoutMs': 45_000
    }));
    await writeFile(join(profile, 'User', 'settings.json'), JSON.stringify({
      'telemetry.telemetryLevel': 'off', 'update.mode': 'none', 'extensions.autoCheckUpdates': false
    }));
    const environment: NodeJS.ProcessEnv = { ...process.env, API_EMMET_HOST_RESULT: result };
    delete environment.ELECTRON_RUN_AS_NODE;
    const child = spawn(executable, [
      workspace, '--extensionDevelopmentPath=' + extension, '--extensionTestsPath=' + join(__dirname, 'host.js'),
      '--user-data-dir=' + profile, '--extensions-dir=' + join(directory, 'extensions'),
      '--disable-extensions', '--disable-workspace-trust', '--skip-welcome', '--skip-release-notes'
    ], { shell: false, windowsHide: true, stdio: 'inherit', env: environment });
    let code: number | null;
    const timeout = setTimeout(() => child.kill(), 120_000);
    try {
      code = await new Promise<number | null>((resolve, reject) => {
        child.once('error', reject);
        child.once('close', resolve);
      });
    } finally {
      clearTimeout(timeout);
    }
    if (code !== 0) {
      throw new Error('VS Code Extension Development Host failed (exit ' + code + ').');
    }
    if (await readFile(result, 'utf8').catch(() => '') !== 'passed') {
      throw new Error('VS Code exited before the extension smoke test reported success.');
    }
    console.log('VS Code Extension Development Host smoke test passed.');
  } finally {
    // The application can briefly retain profile handles on Windows after its test process exits.
    await rm(directory, { recursive: true, force: true, maxRetries: 4, retryDelay: 200 });
  }
}

void main().catch((error: unknown) => {
  console.error(error);
  process.exitCode = 1;
});
