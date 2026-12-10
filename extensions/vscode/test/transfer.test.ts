import { strict as assert } from 'node:assert';
import { join } from 'node:path';
import { test } from 'node:test';
import { ApiSession } from '../src/session';
import { repository, serverDll } from './live-sample';

test('transfer inspection and expansion expose file fields and generated companion source', async t => {
  const path = join(repository, 'tests', 'ApiEmmet.UnitTests', 'Fixtures', 'Compatibility', 'imaging.yaml');
  const session = new ApiSession({
    trusted: () => true, localSpecs: () => [{ alias: 'scans', path }], backendPath: () => serverDll,
    timeoutMs: () => 45_000, cwd: repository, log: () => {}, changed: () => {}
  });
  t.after(() => session.dispose());
  const backend = await session.ready();
  assert.ok(backend);
  const upload = await session.request('endpoint/inspect', { alias: 'scans', method: 'POST', path: '/scans' });
  assert.equal(upload.endpoint.upload, true);
  assert.equal(upload.requestBody?.content[0]?.transfer?.fields[0]?.kind, 'file');
  const download = await session.request('endpoint/inspect', { alias: 'scans', method: 'GET', path: '/scans/latest' });
  assert.equal(download.endpoint.download, true);
  const result = await session.request('abbreviation/expand', {
    abbreviation: 'api:scans:GET:download_scan:csharp-service',
    generationOptions: { responseMediaType: 'image/tiff', downloadStrategy: 'owned', includeDownloadMetadata: true }
  });
  assert.match(result.code, /ReadAsStreamAsync/u);
  assert.equal(result.supportFiles?.[0]?.fileName, 'ApiEmmetTransferSupport.cs');
});
