// Usage: node scripts/validate-cli.mjs <absolute or relative directory containing the published CLI>
import assert from 'node:assert/strict';
import { execFile } from 'node:child_process';
import { promisify } from 'node:util';
import { mkdtemp, copyFile, readFile, rm, symlink, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { resolve, join } from 'node:path';

const dll = resolve(process.argv[2], 'ApiEmmet.Cli.dll');
const fixtures = resolve(import.meta.dirname, '../../../tests/ApiEmmet.UnitTests/Fixtures');
const cwd = await mkdtemp(join(tmpdir(), 'API Emmet contrôle 漢字 '));
const run = async (args, status = 0) => {
  try {
    const { stdout } = await promisify(execFile)('dotnet', [dll, ...args], { cwd, timeout: 30000, windowsHide: true });
    assert.equal(status, 0, args.join(' '));
    return stdout;
  } catch (error) {
    assert.equal(error.code, status, args.join(' ') + ' ' + error.stderr);
    assert.ok(error.stderr);
    return error.stderr;
  }
};
try {
  const spec = 'Données locales.json';
  await copyFile(join(fixtures, 'SampleApi.openapi.json'), join(cwd, spec));
  const options = ['--spec', spec];
  for (const [command, ...args] of [
    ['list'], ['inspect', 'GET', 'GetAlertSeverities'], ['validate'], ['security'], ['schema-list'],
    ['schema-inspect', 'WeatherForecast'], ['dto', 'WeatherForecast'], ['dto-all'],
    ['dto-dependencies', 'GET', 'GetWeatherForecast'], ['expand', 'api:GET:GetAlertSeverities']
  ]) {
    assert.match(await run([command, '--help']), /Usage/);
    await run([command, ...args, ...options]);
    console.log(command, 'passed');
  }
  await run(['inspect', 'api:GET:Missing', ...options], 1);
  await run(['expand', '--wrong'], 2);
  const save = ['dto', 'WeatherForecast', ...options, '--output', 'résultat.cs'];
  await run(save);
  await writeFile(join(cwd, 'résultat.cs'), 'keep');
  await run(save, 1);
  assert.equal(await readFile(join(cwd, 'résultat.cs'), 'utf8'), 'keep');
  await run([...save, '--overwrite']);
  assert.match(await readFile(join(cwd, 'résultat.cs'), 'utf8'), /WeatherForecast/);
  assert.equal(JSON.parse(await run(['profiles', 'list'])).length, 2);
  assert.match(await run(['profiles', 'inspect', 'csharp-net472']), /Newtonsoft/);
  await run(['templates', 'scaffold', 'local', '--output-dir', 'pack']);
  for (const action of ['list', 'validate', 'reload', 'inspect']) {
    assert.match(await run(['templates', action, ...(action === 'inspect' ? ['local'] : []), '--pack-dir', 'pack']), /local/);
  }
  const link = join(cwd, 'link');
  await symlink(join(cwd, 'pack'), link, process.platform === 'win32' ? 'junction' : 'dir');
  assert.match(await run(['templates', 'validate', '--pack-dir', link], 1), /linked/);
  assert.match(await run(['expand', 'api:GET:GetAlertSeverities', ...options, '--template-dir', link], 1), /linked/);
  console.log('Unicode I/O, conflicts, errors, profile and pack commands, linked pack and loose roots passed');
} finally {
  await rm(cwd, { recursive: true, force: true });
}
