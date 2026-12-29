
import { strict as assert } from 'node:assert';
import { execFile } from 'node:child_process';
import { mkdtemp, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { promisify } from 'node:util';
import { Backend, ClientError, RequestCanceled } from '../src/backend';
import { completions } from '../src/editor-model';
import { ApiSession } from '../src/session';
import { repository, serverDll, startSample } from './live-sample';

const execute = promisify(execFile);
const log = () => {};
const timeoutMs = 45_000;

async function measured<T>(task: () => Promise<T>): Promise<[T, number]> {
  const start = performance.now();
  return [await task(), performance.now() - start];
}

function summary(values: number[]) {
  const sorted = [...values].sort((a, b) => a - b);
  return { count: sorted.length, median: sorted[Math.floor((sorted.length - 1) / 2)],
    p95: sorted[Math.ceil(sorted.length * 0.95) - 1] };
}

async function workingSet(pid: number): Promise<number> {
  if (process.platform === 'win32') {
    const { stdout } = await execute('tasklist.exe', ['/FI', 'PID eq ' + pid, '/FO', 'CSV', '/NH']);
    const line = stdout.trim().split('\n').find(row => row.split('","')[1] === String(pid));
    const kib = line?.split('","').at(-1)?.replace(/\D/gu, '');
    assert.ok(kib, 'tasklist reports the backend working set');
    return Number(kib) * 1024;
  }
  const { stdout } = await execute('ps', ['-o', 'rss=', '-p', String(pid)]);
  return Number(stdout.trim()) * 1024;
}

test('real SampleApi, the CLI, and the VS Code session agree on all 27 operations', async t => {
  const sample = await startSample();
  t.after(sample.stop);
  const workspace = await mkdtemp(join(tmpdir(), 'API Emmet live workspace '));
  t.after(() => rm(workspace, { recursive: true, force: true }));
  const file = join(workspace, 'Live SampleApi.json');
  await writeFile(file, sample.spec);
  let starts = 0;
  const session = new ApiSession({
    cwd: workspace, trusted: () => true, backendPath: () => serverDll, timeoutMs: () => timeoutMs, log,
    localSpecs: () => [], changed: state => { if (state === 'starting') { starts++; } }
  });
  t.after(() => session.dispose());

  const [backend, startup] = await measured(() => session.ready());
  const pid = backend.pid;
  assert.ok(pid);
  const idleBytes = await workingSet(pid);
  const [load, loadMs] = await measured(() => session.load({ alias: 'weather', path: file }, async () => false));
  assert.equal(load.api.endpointCount, 27);
  const list = await session.request('endpoint/list', { alias: 'weather', limit: 200 });
  assert.equal(list.total, 27);
  assert.equal(new Set(list.endpoints.map(endpoint => endpoint.identity.method + ' ' + endpoint.identity.path)).size, 27);
  assert.ok(list.endpoints.every(endpoint => endpoint.generation.supported));
  const catalog = await session.templates();
  assert.deepEqual(catalog.templates, ['csharp-inline', 'csharp-service']);
  const schemas = await completions('api:weather:dto:WeatherFore', ['weather'], catalog, undefined, session.request);
  assert.ok(schemas.some(item => item.finish && item.text === 'api:weather:dto:WeatherForecast:model'));
  const model = await session.request('abbreviation/expand', {
    abbreviation: 'api:weather:dto:WeatherForecast:model', dtoOptions: { namespace: 'Test.Live', layout: 'multipleFiles' }
  });
  assert.equal(model.files?.[0]?.fileName, 'WeatherForecast.cs');
  assert.match(model.files![0]!.code, /namespace Test\.Live;/u);
  const combined = await session.request('schema/generateDependencies', {
    abbreviation: 'api:weather:GET:GetWeatherForecast:csharp-service', includeMethod: true
  });
  assert.match(combined.files[0]?.code ?? '', /class ApiClient/u);

  const searches: number[] = [];
  const autocomplete: number[] = [];
  const generation: number[] = [];
  for (let iteration = 0; iteration < 30; iteration++) {
    const [results, searchMs] = await measured(() => session.request('endpoint/search', {
      alias: 'weather', query: 'GetAlertSever'
    }));
    const [matches, autocompleteMs] = await measured(() => completions('api:weather:GET:GetAlertSever',
      ['weather'], catalog, 'csharp-inline', session.request));
    const [expanded, generationMs] = await measured(() => session.request('abbreviation/expand', {
      abbreviation: matches[0]!.text
    }));
    assert.equal(results.endpoints[0]?.identity.operationId, 'GetAlertSeverities');
    assert.match(expanded.code, /"api\/alerts\/severities"/u);
    searches.push(searchMs);
    autocomplete.push(autocompleteMs);
    generation.push(generationMs);
  }
  const warmBytes = await workingSet(pid);
  if (process.env.API_EMMET_MEASURE === '1') {
    console.log('API Emmet measurements ' + JSON.stringify({
      unit: 'ms', startup, loadMs, idleBytes, warmBytes,
      cachedSearch: summary(searches), autocomplete: summary(autocomplete), generation: summary(generation)
    }));
  }

  const cli = join(repository, 'src', 'ApiEmmet.Cli', 'bin', 'Debug', 'net10.0', 'ApiEmmet.Cli.dll');
  const cliResult = await execute('dotnet', [cli, 'list', '--spec', file], { cwd: workspace, timeout: 45_000 });
  for (const endpoint of list.endpoints) {
    assert.ok(cliResult.stdout.includes(endpoint.identity.operationId!), endpoint.identity.operationId);
  }

  const concurrent = await Promise.all(list.endpoints.map(({ identity }) =>
    session.request('endpoint/inspect', { alias: identity.alias, method: identity.method, path: identity.path })));
  assert.equal(concurrent.length, 27);
  assert.ok(concurrent.every(detail => detail.responses.length > 0));
  for (const template of catalog.templates) {
    const generated = await Promise.all(list.endpoints.map(({ identity }) => session.request('abbreviation/expand', {
      abbreviation: ['api', identity.alias, identity.method, identity.operationId, template].join(':')
    })));
    assert.equal(generated.length, 27);
    assert.ok(generated.every(item => item.code.length > 0 && item.template === template));
  }
  assert.equal(starts, 1, 'Search, autocomplete, and expansion reuse the same backend');
  await session.load({ alias: 'second', path: file }, async () => false);
  const ambiguous = await session.request('abbreviation/validate', { abbreviation: 'api:GET:GetAlertSeverities' });
  assert.equal(ambiguous.valid, false);
  assert.ok(ambiguous.diagnostics.some(item => /ambiguous/iu.test(item.code)));
  await assert.rejects(session.request('abbreviation/expand', {
    abbreviation: 'api:weather:GET:GetAlertSeverities:../csharp-service'
  }), ClientError);
  await session.unload('second');
  assert.equal((await session.request('api/list', undefined)).apis.length, 1);

  // Changing the source does not affect the in-memory snapshot until a successful reload.
  await writeFile(file, '{ broken OpenAPI');
  assert.equal((await session.request('endpoint/list', { alias: 'weather' })).total, 27);
  const invalid = await session.refresh(async () => false);
  assert.equal(invalid.failures.length, 1);
  assert.ok(invalid.failures[0]!.diagnostics.length > 0);
  assert.equal((await session.request('endpoint/list', { alias: 'weather' })).total, 27);
  await writeFile(file, sample.spec);
  assert.equal((await session.refresh(async () => false)).reloaded, 1);
  assert.equal((await session.ready()).pid, pid);

  await session.dispose();
  assert.equal(backend.alive, false);
  assert.throws(() => process.kill(pid, 0), { code: 'ESRCH' });
});

const remote = process.env.API_EMMET_TEST_REMOTE_URL;
test('a real HTTPS specification is downloaded only with approval', { skip: !remote }, async t => {
  const fixture = process.env.API_EMMET_FIXTURE_PORT;
  const path = fixture && remote === `https://127.0.0.1:${fixture}/spec`
    ? join(repository, 'extensions/visualstudio/tests/HttpsFixture/bin/Debug/net10.0/HttpsFixture.dll') : serverDll;
  const session = new ApiSession({
    cwd: repository, trusted: () => true, backendPath: () => path, timeoutMs: () => timeoutMs, log,
    localSpecs: () => [], changed: () => {}
  });
  t.after(() => session.dispose());
  const backend = await session.ready();
  const source = { alias: 'remote', url: remote! };
  await assert.rejects(session.load(source, async () => false), RequestCanceled);
  assert.equal((await session.ready()).pid, backend.pid);
  await assert.rejects(backend.request('api/load', source), /--allow-remote/u);
  const loaded = await session.load(source, async approved => approved.href === new URL(remote!).href);
  assert.equal(loaded.api.sourceKind, 'url');
  assert.ok(loaded.api.endpointCount > 0);
  assert.equal(backend.alive, false);
  const optedIn = await session.ready();
  assert.equal((await session.refresh(async () => false)).skipped, 1);
  assert.equal((await session.refresh(async () => true)).reloaded, 1);
  assert.equal((await session.ready()).pid, optedIn.pid);
  await session.restart();
  assert.deepEqual(session.apis, []);
});

test('a missing configured DLL fails before spawning a backend', async () => {
  await assert.rejects(Backend.start({
    path: join(repository, 'missing-backend.dll'), cwd: repository, timeoutMs, log, onLost: () => {}, allowRemote: false
  }), /backend file was not found/u);
});
