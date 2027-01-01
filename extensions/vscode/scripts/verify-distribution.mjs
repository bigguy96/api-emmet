import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { basename } from 'node:path';
import { archiveFiles, sha } from './archive-files.mjs';

const [record, candidate, original] = process.argv.slice(2);
const manifest = JSON.parse(await readFile(record, 'utf8'));
const expected = manifest.artifacts.find(item => basename(item.path) === (original ?? basename(candidate)));
assert.ok(expected, 'Unknown candidate');
const entries = await archiveFiles(candidate);
const names = new Set([...Object.keys(entries), ...Object.keys(expected.entries)]);
for (const name of names) assert.equal(entries[name], expected.entries[name], 'Entry mismatch ' + name);
assert.equal(sha(await readFile(candidate)), expected.sha256, 'Archive mismatch');
console.log('Verified', expected.id, names.size, expected.sha256);
