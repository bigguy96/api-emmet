
import { strict as assert } from 'node:assert';
import { execFile } from 'node:child_process';
import { mkdtemp, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { promisify } from 'node:util';
import { Backend, ClientError } from '../src/backend';
import { completions } from '../src/editor-model';
import { compatibilityFixtures, compatibilityRoot, timetableOperationCount, timetableSpecification } from './compat-fixtures';
import { repository, serverDll } from './live-sample';

const options = {
  path: serverDll, cwd: repository, timeoutMs: 45_000,
  allowRemote: false, log: () => {}, onLost: () => {}
};

test('five unrelated specifications share one JSON-RPC session and drive C# autocomplete', async t => {
  const backend = await Backend.start(options);
  t.after(() => backend.stop());
  const fixtures = await compatibilityFixtures();
  const aliases = fixtures.map(item => item.alias);
  for (const { alias, file, operations } of fixtures) {
    const loaded = await backend.request('api/load', { alias, path: join(compatibilityRoot, file) });
    assert.equal(loaded.api.endpointCount, operations.length);
  }
  const result = await backend.request('api/list', undefined);
  assert.deepEqual(result.apis.map(api => api.alias).sort(), [...aliases].sort());
  const catalog = await backend.request('template/list', undefined);
  for (const spec of fixtures) {
    for (const { method, path, id, supported, diagnostic } of spec.operations) {
      const expectedSelector = id ?? path;
      const endpoint = await backend.request('endpoint/inspect', { alias: spec.alias, method, path });
      assert.equal(endpoint.endpoint.identity.operationId ?? null, id);
      assert.equal(endpoint.endpoint.generation.supported, supported, path);
      if (diagnostic) {
        assert.ok(endpoint.endpoint.generation.diagnostics.some(item => item.message.includes(diagnostic)));
      }
      const prefix = expectedSelector.slice(0, -1);
      const suggestions = await completions('api:' + spec.alias + ':' + method + ':' + prefix, aliases,
        catalog, 'csharp-inline', backend.request);
      const expected = ['api', spec.alias, method, expectedSelector, 'csharp-inline'].join(':');
      const suggested = suggestions.find(item => item.text === expected);
      assert.equal(suggested?.endpoint?.identity.path, path);
      assert.equal(suggested?.finish, supported);
      const validation = await backend.request('abbreviation/validate', { abbreviation: expected });
      assert.equal(validation.valid, true);
      for (const template of catalog.templates) {
        const expand = backend.request('abbreviation/expand', { abbreviation: expected, template });
        if (!supported) {
          await assert.rejects(expand, (error: unknown) =>
            error instanceof ClientError && error.diagnostics.some(item => item.message.includes(diagnostic!)));
          continue;
        }
        const expansion = await expand;
        assert.equal(expansion.template, template);
        assert.equal(expansion.endpoint?.alias, spec.alias);
        assert.match(expansion.code, /requestPath/u);
        assert.doesNotMatch(expansion.code, /SYNTHETIC_/u);
      }
    }
  }

  await backend.request('api/load', { alias: 'shadow-ledger', path: join(compatibilityRoot, 'ledger.yaml') });
  const ambiguous = await backend.request('abbreviation/validate', { abbreviation: 'api:GET:list_ledger_reports' });
  assert.equal(ambiguous.valid, false);
  assert.ok(ambiguous.diagnostics.some(item => /ambiguous/iu.test(item.code)));
  await backend.request('api/unload', { alias: 'shadow-ledger' });

  const temporary = await mkdtemp(join(tmpdir(), 'API Emmet invalid compatibility '));
  t.after(() => rm(temporary, { recursive: true, force: true }));
  const invalid = join(temporary, 'invalid.json');
  await writeFile(invalid, '{');
  await assert.rejects(backend.request('api/load', { alias: 'invalid', path: invalid }), ClientError);
  const secret = 'SYNTHETIC_RPC_CREDENTIAL';
  await writeFile(invalid, JSON.stringify({
    openapi: '3.1.0', info: { title: 'Invalid references', version: '1' },
    paths: {
      '/record': { get: { responses: { '200': {
        description: 'OK', content: { 'application/json': {
          schema: { $ref: 'https://example.invalid/schema?access_token=' + secret + '#/Record' }
        } }
      } } } }
    }
  }));
  await assert.rejects(backend.request('api/load', { alias: 'invalid', path: invalid }), (error: unknown) => {
    assert.ok(error instanceof ClientError);
    assert.ok(error.diagnostics.some(item => /reference/iu.test(item.message)));
    assert.ok(!JSON.stringify([error.message, ...error.diagnostics]).includes(secret));
    return true;
  });
  assert.equal((await backend.request('api/list', undefined)).apis.length, 5);
});

test('paged endpoint discovery and partial completion work with 2,000 operations', async t => {
  const operationCount = timetableOperationCount;
  const temporary = await mkdtemp(join(tmpdir(), 'API Emmet transit timetable '));
  t.after(() => rm(temporary, { recursive: true, force: true }));
  const document = timetableSpecification();
  const path = join(temporary, 'timetable.json');
  await writeFile(path, document);

  const backend = await Backend.start(options);
  t.after(() => backend.stop());
  const [load, loadMs] = await timed(() => backend.request('api/load', { alias: 'transit', path }));
  assert.equal(load.api.endpointCount, operationCount);
  const [firstPage, firstPageMs] = await timed(() => backend.request('endpoint/list', {
    alias: 'transit', offset: 0, limit: 200
  }));
  assert.equal(firstPage.total, operationCount);
  assert.equal(firstPage.nextOffset, 200);
  assert.equal(firstPage.endpoints.length, 200);
  const tail = await backend.request('endpoint/list', { alias: 'transit', offset: 1_990, limit: 200 });
  assert.equal(tail.endpoints.length, 10);
  assert.equal(tail.nextOffset, undefined);
  const catalog = await backend.request('template/list', undefined);
  const search: number[] = [];
  const autocomplete: number[] = [];
  const repeat = process.env.API_EMMET_COMPAT_MEASURE === '1' ? 20 : 3;
  for (let index = 0; index < repeat; index++) {
    const [results, searchMs] = await timed(() => backend.request('endpoint/search', {
      alias: 'transit', query: 'departure_1', limit: 100
    }));
    const [matches, autocompleteMs] = await timed(() => completions(
      'api:transit:GET:departure_19', ['transit'], catalog, 'csharp-service', backend.request));
    assert.equal(results.endpoints.length, 100);
    assert.equal(results.endpoints[0]?.identity.operationId, 'departure_1');
    assert.equal(matches[0]?.endpoint?.identity.operationId, 'departure_19');
    search.push(searchMs);
    autocomplete.push(autocompleteMs);
  }
  const [expansion, generationMs] = await timed(() => backend.request('abbreviation/expand', {
    abbreviation: 'api:transit:GET:departure_1999:csharp-service'
  }));
  assert.match(expansion.code, /"departures\/1999"/u);
  const cli = join(repository, 'src', 'ApiEmmet.Cli', 'bin', 'Debug', 'net10.0', 'ApiEmmet.Cli.dll');
  const [{ stdout }, cliListMs] = await timed(() => promisify(execFile)('dotnet', [cli, 'list', '--spec', path],
    { cwd: temporary, timeout: 45_000 }));
  assert.match(stdout, /\(2000 operations\)/u);
  assert.match(stdout, /\bdeparture_1999\b/u);
  if (process.env.API_EMMET_COMPAT_MEASURE === '1') {
    console.log('Compatibility benchmark ' + JSON.stringify({
      operationCount, fileBytes: Buffer.byteLength(document), loadMs, firstPageMs, generationMs, cliListMs,
      search: percentiles(search), autocomplete: percentiles(autocomplete)
    }));
  }
});

async function timed<T>(task: () => Promise<T>): Promise<[T, number]> {
  const start = performance.now();
  return [await task(), performance.now() - start];
}

function percentiles(values: number[]) {
  const sorted = [...values].sort((a, b) => a - b);
  return { count: values.length, medianMs: sorted[Math.ceil(values.length / 2) - 1],
    p95Ms: sorted[Math.ceil(values.length * 0.95) - 1] };
}
