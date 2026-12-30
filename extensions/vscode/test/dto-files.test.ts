import { strict as assert } from 'node:assert';
import { mkdir, mkdtemp, readFile, readdir, rename, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { saveGeneratedFiles, validateGeneratedFiles } from '../src/dto-files';

test('rejects traversal, reserved filenames and case-insensitive collisions', () => {
  for (const name of ['../escape.cs', 'a\\escape.cs', 'C:escape.cs', 'CON.cs', 'x.cs\n']) {
    assert.throws(() => validateGeneratedFiles([{ fileName: name, code: '' }]), /unsafe/u);
  }
  assert.throws(() => validateGeneratedFiles([
    { fileName: 'Cargo.cs', code: '' }, { fileName: 'cargo.cs', code: '' }
  ]), /duplicate/u);
});

test('a replaced output folder invalidates approval before any new file is created', async t => {
  const parent = await mkdtemp(join(tmpdir(), 'API Emmet replacement '));
  t.after(() => rm(parent, { recursive: true, force: true }));
  const folder = join(parent, 'selected');
  await mkdir(folder);
  await writeFile(join(folder, 'Existing.cs'), 'original');
  await assert.rejects(saveGeneratedFiles(folder, [
    { fileName: 'New.cs', code: 'new' }, { fileName: 'Existing.cs', code: 'reviewed' }
  ], async () => {
    await rename(folder, join(parent, 'old'));
    await mkdir(folder);
    return true;
  }, () => true));
  assert.deepEqual(await readdir(folder), []);
  assert.equal(await readFile(join(parent, 'old', 'Existing.cs'), 'utf8'), 'original');
});

test('preflights DTO files and replaces only confirmed, unchanged files', async t => {
  const folder = await mkdtemp(join(tmpdir(), 'API Emmet DTO '));
  t.after(() => rm(folder, { recursive: true, force: true }));
  const fileName = 'Cargo.cs';
  const file = join(folder, fileName);
  const dto = { fileName, code: 'new code' };
  const preexisting = 'original longer code';
  await writeFile(file, preexisting);
  assert.equal(await saveGeneratedFiles(folder, [dto], async conflicts => {
    assert.deepEqual(conflicts, [fileName]);
    return false;
  }, () => true), false);
  assert.equal(await readFile(file, 'utf8'), preexisting);
  assert.equal(await saveGeneratedFiles(folder, [dto], async () => true, () => true), true);
  assert.equal(await readFile(file, 'utf8'), dto.code);

  await assert.rejects(saveGeneratedFiles(folder, [dto], async () => {
    await writeFile(file, preexisting);
    return true;
  }, () => true), /changed/u);
  assert.equal(await readFile(file, 'utf8'), preexisting);
  await assert.rejects(saveGeneratedFiles(folder, [dto], async () => true, () => false), /Trust/u);
  await mkdir(join(folder, 'Directory.cs'));
  await assert.rejects(saveGeneratedFiles(folder, [{ fileName: 'Directory.cs', code: 'x' }], async () => true, () => true),
    /special file/u);
  assert.equal(await saveGeneratedFiles(folder, [{ fileName: 'New.cs', code: 'new' }], async () => {
    assert.fail('new files do not require overwrite confirmation');
  }, () => true), true);
  assert.equal(await readFile(join(folder, 'New.cs'), 'utf8'), 'new');
});
