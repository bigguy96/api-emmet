import { strict as assert } from 'node:assert';
import { join } from 'node:path';
import { test } from 'node:test';
import { ApiSession } from '../src/session';
import { repository, serverDll } from './live-sample';

test('the extension session discovers authentication and forwards preview options to the backend', async t => {
  const fixture = join(repository, 'tests', 'ApiEmmet.UnitTests', 'Fixtures', 'Authentication.yaml');
  const session = new ApiSession({
    trusted: () => true, localSpecs: () => [{ alias: 'registry', path: fixture }], backendPath: () => serverDll,
    timeoutMs: () => 45_000, cwd: repository, log: () => {}, changed: () => {}
  });
  t.after(() => session.dispose());
  await session.ready();
  assert.equal(session.authenticationGeneration, true);

  const details = await session.request('endpoint/inspect', { alias: 'registry', method: 'POST', operationId: 'Publish' });
  assert.deepEqual(details.authentication.map(option => option.index), [0, 1, 2]);
  assert.equal(details.authentication[2]!.anonymous, true);
  assert.ok(details.parameters.some(parameter => parameter.name === 'x-correlation-id' && parameter.required));
  assert.ok(details.authenticationStrategies?.includes('credentialProvider'));
  const security = await session.request('security/list', { alias: 'registry' });
  assert.equal(security.schemes.find(item => item.scheme.id === 'oauth')?.scheme.flows.length, 4);
  assert.ok(!JSON.stringify([details, security]).includes('SYNTHETIC_'));

  const abbreviation = 'api:registry:POST:Publish:csharp-inline';
  const provider = await session.request('abbreviation/expand', { abbreviation, generationOptions: {
    authentication: 'credentialProvider', authenticationAlternative: 0, includeOptionalHeaders: false
  } });
  assert.match(provider.code, /AllowAutoRedirect = false/u);
  assert.match(provider.code, /x-correlation-id/u);
  assert.doesNotMatch(provider.code, /X-Trace|SYNTHETIC_/u);
  const external = await session.request('abbreviation/expand', {
    abbreviation, generationOptions: { authentication: 'httpClientHandler' }
  });
  assert.doesNotMatch(external.code, /getCredential|apiCredentialQuery/u);
  assert.match(external.code, /X-Trace/u);
});
