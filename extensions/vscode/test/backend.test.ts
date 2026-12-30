
import { strict as assert } from 'node:assert';
import { createHash } from 'node:crypto';
import { mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { test } from 'node:test';
import { Backend, ClientError, RequestCanceled } from '../src/backend';
import { completions } from '../src/editor-model';
import type { Call, Protocol } from '../src/protocol';
import { ApiSession } from '../src/session';

const root = resolve(__dirname, '../../../..');
const backendPath = join(root, 'src', 'ApiEmmet.Server', 'bin', 'Debug', 'net10.0', 'ApiEmmet.Server.dll');
const fixture = join(root, 'tests', 'ApiEmmet.UnitTests', 'Fixtures', 'SampleApi.openapi.json');
const settings = { path: backendPath, cwd: root, allowRemote: false, timeoutMs: 20_000, log: () => {}, onLost: () => {} };

test('replays shared v1 requests with the extension transport', async t => {
  const cwd = join(root, 'tests', 'ApiEmmet.UnitTests');
  const { exchanges } = JSON.parse(await readFile(join(cwd, 'Fixtures', 'protocol-v1.json'), 'utf8')) as {
    exchanges: {
      request: { [M in keyof Protocol]: { method: M; params: Protocol[M]['params'] } }[keyof Protocol];
      response: { result?: object; error?: { code: number } };
      contains?: string;
      codeSha256?: string;
    }[];
  };
  // Backend owns initialization, request IDs and shutdown. The server test checks raw envelopes.
  const backend = await Backend.start({ ...settings, cwd });
  t.after(() => backend.stop());
  for (const { request, response, contains, codeSha256 } of exchanges) {
    if (request.method === 'initialize' || request.method === 'shutdown') { continue; }
    const pending = backend.request(request.method, request.params);
    if (response.error) {
      assert.equal(response.error.code, -32000);
      await assert.rejects(pending, ClientError);
      continue;
    }
    const result = await pending;
    assert.ok(response.result);
    assert.partialDeepStrictEqual(result, response.result);
    if (codeSha256) {
      const code = (result as { code: string }).code.replaceAll('\r\n', '\n');
      assert.equal(createHash('sha256').update(code).digest('hex'), codeSha256);
    }
    if (request.method === 'template/scaffold' && request.params.mode === 'dto') {
      const manifest = JSON.parse((result as Record<string, string>)['manifest.json']!) as { modes: string[] };
      assert.deepEqual(manifest.modes, ['dto', 'enum']);
    }
    if (contains) { assert.ok(JSON.stringify(result).includes(contains)); }
  }
});

test('discovers profiles, validates packs and previews legacy source over stdio', async t => {
  const backend = await Backend.start(settings);
  t.after(() => backend.stop());
  const profiles = await backend.request('profile/list', undefined);
  assert.deepEqual(profiles.map(p => p.id), ['csharp-net10', 'csharp-net472']);
  const detected = await backend.request('profile/detect', {
    projects: ['<Project><PropertyGroup><TargetFrameworkVersion>v4.7.2</TargetFrameworkVersion></PropertyGroup></Project>']
  });
  assert.equal(detected.suggested, 'csharp-net472');
  for (const method of ['template/packs', 'template/reload', 'template/validate'] as const) {
    const catalog = await backend.request(method, { directories: [] });
    assert.deepEqual(catalog.diagnostics, []);
    assert.equal(catalog.packs.length, 2);
  }
  const files = await backend.request('template/scaffold', { id: 'custom', profile: detected.suggested });
  assert.equal(JSON.parse(files['manifest.json']!).id, 'custom');
  await backend.request('api/load', { alias: 'weather', path: fixture });
  await assert.rejects(backend.request('profile/detect', { projects: ['é'.repeat(530000)] }), /message limit/);
  assert.equal((await backend.request('api/list', undefined)).apis.length, 1);
  const result = await backend.request('template/preview', {
    abbreviation: 'api:weather:GET:GetAlertSeverities:csharp-service',
    generationOptions: { selection: { profile: detected.suggested } }
  });
  assert.match(result.code, /Newtonsoft.Json/);
  assert.doesNotMatch(result.code, /using var/);
});

// These tests exercise the real transport and use the SampleApi capture without requiring a network listener.
test('initializes, loads JSON, browses and inspects, expands, and shuts down over stdio', async t => {
  const backend = await Backend.start(settings);
  t.after(() => backend.stop());
  const load = await backend.request('api/load', { alias: 'weather', path: fixture });
  assert.equal(load.api.endpointCount, 27);
  const page = await backend.request('endpoint/list', { alias: 'weather', limit: 3 });
  assert.equal(page.total, 27);
  assert.equal(page.nextOffset, 3);
  assert.equal(page.endpoints.length, 3);
  const { endpoints } = await backend.request('endpoint/search', { query: 'GetAlertSever', alias: 'weather' });
  assert.equal(endpoints[0]?.identity.operationId, 'GetAlertSeverities');
  const exact = await backend.request('endpoint/search', { query: '/api/alerts/severities' });
  const endpoint = exact.endpoints[0]!.identity;
  assert.equal(endpoint.operationId, 'GetAlertSeverities');
  const details = await backend.request('endpoint/inspect', { alias: 'weather', method: 'GET', path: endpoint.path });
  assert.ok(details.responses.some(response => response.statusCode === '200'));

  const catalog = await backend.request('template/list', undefined);
  const suggestions = await completions('api:weather:GET:GetAlertSever', ['weather'], catalog, 'csharp-inline', backend.request);
  assert.equal(suggestions[0]?.text, 'api:weather:GET:GetAlertSeverities:csharp-inline');
  assert.equal(suggestions[0]?.endpoint?.identity.path, '/api/alerts/severities');
  assert.equal(suggestions[0]?.finish, true);
  let suggestionCalls = 0;
  const countSuggestions: Call = (method, params, signal) => {
    suggestionCalls++;
    return backend.request(method, params, signal);
  };
  const templates = await completions('api:GET:GetAlertSeverities:csharp-', ['weather'], catalog, undefined, countSuggestions);
  assert.equal(suggestionCalls, 1);
  assert.deepEqual(templates.map(item => item.text).sort(), [
    'api:weather:GET:GetAlertSeverities:csharp-inline',
    'api:weather:GET:GetAlertSeverities:csharp-service'
  ]);

  for (const item of templates) {
    const generation = await backend.request('abbreviation/expand', { abbreviation: item.text });
    assert.match(generation.code, /"api\/alerts\/severities"/u);
    assert.ok(Array.isArray(generation.diagnostics));
  }
  const invalid = await backend.request('abbreviation/validate', { abbreviation: 'api:BOGUS:test' });
  assert.equal(invalid.valid, false);
  await assert.rejects(backend.request('abbreviation/expand', { abbreviation: 'api:BOGUS:test' }),
    (error: unknown) => error instanceof ClientError && error.diagnostics.length > 0);
  await backend.stop();
  assert.equal(backend.alive, false);
});

test('cancels outstanding requests and keeps the framed connection usable', async t => {
  const backend = await Backend.start(settings);
  t.after(() => backend.stop());
  const controller = new AbortController();
  const request = backend.request('api/load', { alias: 'cancelable', path: fixture }, controller.signal);
  controller.abort();
  const committed = await request.then(() => true, (error: unknown) => {
    assert.ok(error instanceof RequestCanceled);
    return false;
  });
  const { apis } = await backend.request('api/list', undefined);
  assert.equal(apis.length, committed ? 1 : 0);
  await assert.rejects(backend.request('api/list', undefined, controller.signal), RequestCanceled);
});

test('stops waiting when backend initialization times out', async () => {
  await assert.rejects(Backend.start({ ...settings, timeoutMs: 1 }), /timed out/u);
});

test('blocks Restricted Mode and remote requests without approval, reloads YAML, and recovers the local catalog', async t => {
  let trusted = false;
  let configuredReads = 0;
  let observeStop: () => void = () => {};
  const stopped = new Promise<void>(done => { observeStop = done; });
  const directory = await mkdtemp(join(tmpdir(), 'api-emmet-extension-'));
  const yaml = join(directory, 'tiny.yaml');
  const spec = (operationId: string) => [
    'openapi: 3.0.3',
    'info: { title: Tiny, version: v1 }',
    'paths:',
    '  /items:',
    '    get:',
    '      operationId: ' + operationId,
    '      responses: { "204": { description: Success } }'
  ].join('\n');
  await writeFile(yaml, spec('Original'));
  const session = new ApiSession({
    cwd: root, log: () => {}, trusted: () => trusted,
    localSpecs: () => { configuredReads++; return [{ alias: 'sample', path: fixture, folder: root }]; },
    backendPath: () => backendPath, timeoutMs: () => 20_000,
    changed: status => { if (status === 'stopped') { observeStop(); } }
  });
  t.after(async () => {
    await session.dispose();
    await rm(directory, { recursive: true, force: true });
  });

  await assert.rejects(session.ready(), /Trust this workspace/u);
  assert.equal(configuredReads, 0);
  await assert.rejects(session.request('template/validate', { directories: [directory] }), /Trust/);
  await assert.rejects(session.request('template/scaffold', { id: 'custom' }), /Trust/);
  trusted = true;

  let decisions = 0;
  await assert.rejects(session.load({ alias: 'remote', url: 'https://example.invalid/spec' }, async () => {
    decisions++;
    return false;
  }), RequestCanceled);
  assert.equal(decisions, 1);
  assert.equal(configuredReads, 0);

  await session.load({ alias: 'yaml', path: yaml }, async () => false);
  const before = await session.request('api/list', undefined);
  assert.deepEqual(before.apis.map(api => api.alias), ['sample', 'yaml']);
  await writeFile(yaml, spec('Updated'));
  const reload = await session.refresh(async () => false);
  assert.equal(reload.reloaded, 2);
  const search = await session.request('endpoint/search', { query: 'Updated', alias: 'yaml' });
  assert.equal(search.endpoints[0]?.identity.operationId, 'Updated');

  const readsBeforeRecovery = configuredReads;
  const previousPid = (await session.ready()).pid;
  assert.ok(previousPid);
  process.kill(previousPid);
  await stopped;
  const recovered = await session.request('api/list', undefined);
  assert.notEqual((await session.ready()).pid, previousPid);
  assert.deepEqual(recovered.apis.map(api => api.alias), ['sample', 'yaml']);
  assert.equal(configuredReads, readsBeforeRecovery + 1);
  await session.unload('sample');
  await rm(yaml);
  await session.restart();
  assert.equal(session.apis.length, 0);
  await writeFile(yaml, spec('Restored'));
  assert.equal((await session.refresh(async () => false)).added, 1);
  await session.restart();
  assert.deepEqual(session.apis.map(api => api.alias), ['yaml']);
});
