// Run after dotnet build and npm run build. No network, generated source execution or credentials.
import assert from 'node:assert/strict';
import { mkdtemp, writeFile, stat, rm } from 'node:fs/promises';
import { join, resolve } from 'node:path';
import { tmpdir } from 'node:os';
import { execFile } from 'node:child_process';
import { promisify } from 'node:util';
import { Backend } from '../out/src/backend.js';
import { completions } from '../out/src/editor-model.js';
import { timetableSpecification } from '../out/test/compat-fixtures.js';

const root = resolve(import.meta.dirname, '../../..');
const path = join(root, 'src/ApiEmmet.Server/bin/Debug/net10.0/ApiEmmet.Server.dll');
const directory = await mkdtemp(join(tmpdir(), 'Emmet validation é '));
const report = { bytes: {}, timingsMs: {}, workingSet: {} };
const start = () => Backend.start({ path, cwd: directory, allowRemote: false, timeoutMs: 60000, log() {}, onLost() {} });
async function measure(key, n, task) {
  const times = [];
  for (let i = 0; i < n; ++i) {
    const now = performance.now();
    await task(i);
    times.push(+(performance.now() - now).toFixed(2));
  }
  const sorted = [...times].sort((a, b) => a - b);
  report.timingsMs[key] = { n, median: sorted[Math.ceil(n / 2) - 1], p95: sorted[Math.ceil(n * .95) - 1], times };
}

let backend;
async function memory(key) {
  if (process.platform !== 'win32') return;
  const { stdout } = await promisify(execFile)('tasklist.exe', ['/FI', 'PID eq ' + backend.pid, '/FO', 'CSV', '/NH']);
  const row = stdout.split('\n').find(s => s.split('","')[1] === String(backend.pid));
  report.workingSet[key] = Number(row.split('","').at(-1).replace(/\D/g, '')) * 1024;
}
try {
  const cases = {
    small: join(root, 'tests/ApiEmmet.UnitTests/Fixtures/Compatibility/courier.json'),
    weather: join(root, 'tests/ApiEmmet.UnitTests/Fixtures/SampleApi.openapi.json'),
    transit: join(directory, 'transit.json'), batch: join(directory, 'batch.json')
  };
  await writeFile(cases.transit, timetableSpecification());
  const schemas = Object.fromEntries(Array.from({ length: 200 }, (_, i) =>
    ['Model' + i, { type: 'object', properties: { id: { type: 'integer' }, label: { type: 'string' } } }]));
  await writeFile(cases.batch, JSON.stringify({ openapi: '3.1.0', paths: {}, components: { schemas },
    info: { title: 'Batch', version: '1' } }));
  await measure('firstStart', 1, async () => { backend = await start(); });
  await backend.stop();
  for (let i = 0; i < 5; ++i) {
    const now = performance.now();
    backend = await start();
    (report.restartMs ??= []).push(+(performance.now() - now).toFixed(2));
    if (i < 4) await backend.stop();
  }
  await memory('idle');
  const call = backend.request;
  for (const [alias, path] of Object.entries(cases)) {
    report.bytes[alias] = (await stat(path)).size;
    await measure(alias + 'Load', 5, async i => {
      await call('api/load', { alias, path });
      if (i < 4) await call('api/unload', { alias });
    });
  }
  await measure('reload', 10, () => call('api/reload', { alias: 'weather' }));
  const catalog = await call('template/list');
  const search = () => call('endpoint/search', { alias: 'transit', query: 'departure_1', limit: 100 });
  assert.equal((await search()).endpoints.length, 100);
  await measure('cachedSearch', 20, search);
  await measure('complete', 20, () => completions('api:transit:GET:departure_19', ['transit'], catalog, 'csharp-service', call));
  const abbreviation = 'api:weather:GET:GetAlertSeverities:csharp-service';
  const expand = () => call('abbreviation/expand', { abbreviation });
  assert.match((await expand()).code, /GetAlertSeverities/);
  await measure('service', 20, expand);
  await measure('preview472', 20, () => call('template/preview', { abbreviation,
    generationOptions: { selection: { profile: 'csharp-net472' } } }));
  await measure('singleDto', 20, () => call('schema/generate', { alias: 'weather', schema: 'WeatherForecast' }));
  await measure('dependencies', 20, () => call('schema/generateDependencies', {
    abbreviation: 'api:weather:GET:GetWeatherForecast:csharp-service', includeMethod: true
  }));
  await measure('batch200', 5, async () => {
    const result = await call('schema/generateAll', { alias: 'batch', options: { layout: 'multipleFiles' } });
    assert.equal(result.files.length, 200);
  });
  await memory('beforeConcurrent');
  await measure('eightParallel', 10, () => Promise.all(Array.from({ length: 8 }, expand)));
  await memory('afterConcurrent');
  console.log(JSON.stringify(report, null, 2));
} finally {
  await backend?.stop();
  await rm(directory, { recursive: true, force: true });
}
