
import { strict as assert } from 'node:assert';
import { mkdtemp, mkdir, realpath, rm, symlink, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { launchArguments } from '../src/backend';
import { localPath, remoteUrl } from '../src/sources';

test('launches a backend DLL with separate process arguments', () => {
  const path = join(tmpdir(), 'api emmet & backend.dll');
  assert.deepEqual(launchArguments(path, true), { command: 'dotnet', args: [path, '--allow-remote'] });
  assert.throws(() => launchArguments('workspace-supplied.dll', false), /absolute local path/u);
  assert.throws(() => launchArguments('/\\server\\share\\backend.dll', false), /absolute local path/u);
});

test('accepts HTTPS destinations and refuses URL credentials, insecure protocols, queries, and fragments', () => {
  assert.equal(remoteUrl('https://example.invalid/openapi.yaml').origin, 'https://example.invalid');
  for (const url of ['http://example.invalid/x', 'https://user:secret@example.invalid/x',
    'https://example.invalid/x?key=secret', 'https://example.invalid/x#secret', 'https://@example.invalid/x']) {
    assert.throws(() => remoteUrl(url), error => error instanceof Error && !error.message.includes('secret'));
  }
});

test('resolves a folder-relative path and rejects paths or links that escape it', async t => {
  const base = await mkdtemp(join(tmpdir(), 'api-emmet-source-'));
  t.after(() => rm(base, { recursive: true, force: true }));
  const folder = join(base, 'workspace');
  const outside = join(base, 'outside');
  await mkdir(folder);
  await mkdir(outside);
  await writeFile(join(folder, 'spec.yaml'), '');
  await writeFile(join(outside, 'spec.yaml'), '');
  await symlink(outside, join(folder, 'link'), process.platform === 'win32' ? 'junction' : 'dir');
  assert.equal(await localPath({ alias: 'ok', folder, path: 'spec.yaml' }), await realpath(join(folder, 'spec.yaml')));
  for (const path of ['../outside/spec.yaml', 'link/spec.yaml']) {
    await assert.rejects(localPath({ alias: 'blocked', folder, path }), /outside its workspace folder/u);
  }
});
