
import { strict as assert } from 'node:assert';
import { spawn } from 'node:child_process';
import { test } from 'node:test';
import { Backend, type Log, RequestCanceled } from '../src/backend';

const peer = String.raw`
  const rpc = require(process.argv[1]);
  const mode = process.argv[2];
  const connection = rpc.createMessageConnection(
    new rpc.StreamMessageReader(process.stdin), new rpc.StreamMessageWriter(process.stdout)
  );
  connection.onRequest('initialize', () => ({
    protocolVersion: 1, capabilities: { remoteLoading: false }
  }));
  connection.onRequest('api/list', () => {
    if (mode === 'large') { return { apis: [], padding: 'x'.repeat(2 * 1024 * 1024) }; }
    if (mode === 'stall') { return new Promise(() => {}); }
    if (mode === 'oversized' || mode === 'duplicate' || mode === 'header') {
      process.stdout.write(mode === 'oversized' ? 'Content-Length: 16777217\r\n\r\n' :
        mode === 'duplicate' ? 'Content-Length: 1\r\nContent-Length: 2\r\n\r\n' : 'X'.repeat(4097));
      return new Promise(() => {});
    }
    process.stderr.write('SYNTHETIC_DIAGNOSTIC_SECRET');
    process.stdout.write('Content-Length: 1\r\n\r\n{');
    return new Promise(() => {});
  });
  connection.onRequest('api/load', () => mode === 'stall' ? new Promise(() => {}) :
    new Promise(resolve => setTimeout(() => resolve({ api: { alias: 'committed' }, diagnostics: [] }), 50)));
  connection.listen();
`;

async function connect(mode: string, onLost: () => void, log: Log = () => {}) {
  const child = spawn(process.execPath, ['-e', peer, require.resolve('vscode-jsonrpc/node'), mode],
    { stdio: 'pipe', shell: false, windowsHide: true });
  return Backend.initialize(child, { allowRemote: false, timeoutMs: 2_000, log, onLost });
}

test('multi-megabyte responses retain framing across pipe reads', async t => {
  const backend = await connect('large', () => {});
  t.after(() => backend.stop());
  for (let i = 0; i < 6; i++) {
    const start = performance.now();
    const reply = await backend.request('api/list', undefined);
    assert.deepEqual(reply.apis, []);
    assert.equal((reply as { apis: unknown[]; padding?: string }).padding?.length, 2 * 1024 * 1024);
    if (process.env.API_EMMET_MEASURE === '1') {
      t.diagnostic('2 MiB round trip ms ' + (performance.now() - start).toFixed(2));
    }
  }
});

for (const mode of ['oversized', 'duplicate', 'header']) {
  test('rejects malformed framing before reading the body: ' + mode, async t => {
    const backend = await connect(mode, () => {});
    t.after(() => backend.stop());
    await assert.rejects(backend.request('api/list', undefined), /Could not reach/u);
    assert.equal(backend.alive, false);
  });
}

test('malformed backend JSON closes the connection and reaps the peer', async t => {
  let lost = 0;
  const messages: string[] = [];
  const backend = await connect('malformed', () => { lost++; }, message => messages.push(message));
  t.after(() => backend.stop());
  await assert.rejects(backend.request('api/list', undefined), /Could not reach/u);
  assert.equal(backend.alive, false);
  assert.equal(lost, 1);
  await backend.stop();
  assert.ok(!messages.join('\n').includes('SYNTHETIC_DIAGNOSTIC_SECRET'));
  assert.throws(() => process.kill(backend.pid!, 0), { code: 'ESRCH' });
});

test('unanswered canceled reads cannot accumulate indefinitely', async t => {
  const backend = await connect('stall', () => {});
  t.after(() => backend.stop());
  for (let i = 0; i < 128; i++) {
    const cancel = new AbortController();
    const read = backend.request('api/list', undefined, cancel.signal);
    cancel.abort();
    await assert.rejects(read, RequestCanceled);
  }
  await assert.rejects(backend.request('api/list', undefined), /unanswered/u);
  assert.equal(backend.alive, false);
});

test('a late cancel preserves the authoritative successful result of a catalog write', async t => {
  const backend = await connect('commit', () => {});
  t.after(() => backend.stop());
  const cancel = new AbortController();
  const result = backend.request('api/load', { alias: 'committed', path: 'ignored' }, cancel.signal);
  cancel.abort();
  assert.equal((await result).api.alias, 'committed');
  assert.equal(backend.alive, true);
});

test('a timed-out catalog mutation retires its backend to avoid uncertain cache state', async t => {
  const backend = await connect('stall', () => {});
  t.after(() => backend.stop());
  await assert.rejects(backend.request('api/load', { alias: 'stall', path: 'ignored' }), /timed out/u);
  assert.equal(backend.alive, false);
});

test('explicit generation targets require capable peers while basic calls remain available', async t => {
  const backend = await connect('commit', () => {});
  t.after(() => backend.stop());
  await assert.rejects(backend.request('abbreviation/expand', {
    abbreviation: 'api:GET:Lookup', generationOptions: { selection: { profile: 'csharp-net472' } }
  }), /Update the API Emmet backend/);
  await assert.rejects(backend.request('schema/generateAll', {
    alias: 'test', options: { selection: { pack: 'custom' } }
  }), /Update the API Emmet backend/);
  assert.equal((await backend.request('api/load', { alias: 'committed', path: 'ignored' })).api.alias, 'committed');
});
