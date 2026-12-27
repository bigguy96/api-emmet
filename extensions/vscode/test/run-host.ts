
import { spawn } from 'node:child_process';
import { cp, copyFile, mkdir, mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { repository, startSample } from './live-sample';
import { compatibilityFixtures, compatibilityRoot, timetableSpecification } from './compat-fixtures';

async function main(): Promise<void> {
  const executable = process.env.VS_CODE_EXECUTABLE;
  if (!executable) {
    throw new Error('Set VS_CODE_EXECUTABLE to the installed VS Code application executable.');
  }
  const extension = resolve(__dirname, '../..');
  const restricted = process.env.API_EMMET_TEST_RESTRICTED === '1';
  const directory = await mkdtemp(join(tmpdir(), 'API Emmet VS Code host '));
  try {
    const workspace = join(directory, 'workspace');
    const profiles = process.env.API_EMMET_TEST_PROFILES === '1';
    const target = profiles ? join(directory, 'multi.code-workspace') : workspace;
    const pack = join(directory, 'trusted pack');
    const profile = join(directory, 'profile');
    const result = join(directory, 'result');
    await mkdir(join(workspace, '.vscode'), { recursive: true });
    await mkdir(join(profile, 'User'), { recursive: true });
    let configurations: { alias: string; path: string }[];
    if (process.env.API_EMMET_TEST_COMPATIBILITY === '1') {
      const fixtures = await compatibilityFixtures();
      await Promise.all(fixtures.map(({ file }) => copyFile(join(compatibilityRoot, file), join(workspace, file))));
      await writeFile(join(workspace, 'timetable.json'), timetableSpecification());
      configurations = fixtures.slice(0, -1).map(({ alias, file }) => ({ alias, path: file }));
    } else {
      const sample = await startSample();
      try {
        await writeFile(join(workspace, 'SampleApi.openapi.json'), sample.spec);
      } finally {
        await sample.stop();
      }
      configurations = [{ alias: 'weather', path: 'SampleApi.openapi.json' }];
    }
    await writeFile(join(workspace, '.vscode', 'settings.json'), JSON.stringify({
      'apiEmmet.specifications': configurations,
      'apiEmmet.backendPath': 'untrusted-workspace-backend.dll',
      'apiEmmet.requestTimeoutMs': 45_000
    }));
    if (profiles) {
      const sibling = join(directory, 'other');
      await mkdir(sibling);
      await writeFile(target, JSON.stringify({ folders: [{ path: workspace }, { path: sibling }] }));
      await writeFile(join(sibling, 'modern.csproj'),
        '<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>');
      await writeFile(join(workspace, 'legacy.csproj'),
        '<Project><PropertyGroup><TargetFrameworkVersion>v4.7.2</TargetFrameworkVersion></PropertyGroup></Project>');
      await writeFile(join(workspace, 'client.cs'), 'api:weather:GET:GetAlertSeverities:csharp-service');
      await cp(join(repository, 'src/ApiEmmet.Core/Templates/CSharp472'), pack, { recursive: true });
      const manifest = join(pack, 'manifest.json');
      await writeFile(manifest, JSON.stringify({ ...JSON.parse(await readFile(manifest, 'utf8')), id: 'validation' }));
      const service = join(pack, 'csharp-service.sbn');
      await writeFile(service, '// verified {{ profile.id }}\n' + await readFile(service, 'utf8'));
    }
    await writeFile(join(profile, 'User', 'settings.json'), JSON.stringify({
      ...(profiles ? { 'apiEmmet.detectFramework': true, 'apiEmmet.templateDirectories': [pack],
        'apiEmmet.templatePack': 'validation' } : {}),
      'telemetry.telemetryLevel': 'off', 'update.mode': 'none', 'extensions.autoCheckUpdates': false,
      'security.workspace.trust.startupPrompt': 'never', 'security.workspace.trust.banner': 'never',
      'editor.wordBasedSuggestions': 'off', 'chat.disableAIFeatures': true
    }));
    const environment: NodeJS.ProcessEnv = { ...process.env, API_EMMET_HOST_RESULT: result };
    delete environment.ELECTRON_RUN_AS_NODE;
    const child = spawn(executable, [
      target, '--extensionDevelopmentPath=' + extension, '--extensionTestsPath=' + join(__dirname, 'host.js'),
      '--user-data-dir=' + profile, '--extensions-dir=' + join(directory, 'extensions'),
      '--disable-extensions', ...(restricted ? [] : ['--disable-workspace-trust']), '--skip-welcome', '--skip-release-notes'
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
