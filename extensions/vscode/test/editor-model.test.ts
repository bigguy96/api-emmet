
import { strict as assert } from 'node:assert';
import { test } from 'node:test';
import { abbreviationAt, completions, endpointAbbreviation, indentCode } from '../src/editor-model';
import type { Call, Endpoint } from '../src/protocol';

test('finds the whole abbreviation at the cursor and leaves surrounding C# alone', () => {
  const line = '  var result = api:GET:GetLocations; Keep();';
  const span = abbreviationAt(line, line.indexOf('Locations'));
  assert.equal(span?.text, 'api:GET:GetLocations');
  assert.equal(line.slice(0, span?.start), '  var result = ');
  assert.equal(line.slice(span?.end), '; Keep();');
  assert.equal(abbreviationAt('otherapi:GET:GetLocations', 20), undefined);
  assert.equal(abbreviationAt('Call(foo.api:GET:test)', 19), undefined);
  assert.equal(abbreviationAt('{api:GET:/items/{id}}', 13)?.text, 'api:GET:/items/{id}');
  assert.equal(abbreviationAt('api:', 4)?.text, 'api:');
  assert.equal(abbreviationAt('αapi:GET:Other', 10), undefined);
  assert.equal(abbreviationAt('var x = api:GET:Op??fallback;', 17)?.text, 'api:GET:Op');
  assert.equal(abbreviationAt('var x = api:GET:Op+other;', 17)?.text, 'api:GET:Op');
  const dto = 'api:weather:dto:A%3AB:model';
  assert.equal(abbreviationAt(dto + ';', dto.length)?.text, dto);
});

test('indents continuation lines with the existing indentation and preserves CRLF', () => {
  assert.equal(indentCode('first\n    second\n\nlast\n', '\t  api:GET:id', '\r\n'),
    'first\r\n\t      second\r\n\r\n\t  last');
  assert.equal(indentCode('one\n', 'api:GET:id', '\n'), 'one');
});

test('offers progressive aliases and methods before calling the backend', async () => {
  const noCalls: Call = async () => { throw new Error('Unexpected RPC call'); };
  const catalog = { templates: ['csharp-inline', 'csharp-service'], defaultTemplate: 'csharp-service' };
  assert.deepEqual(await completions('api:we', ['Weather'], catalog, undefined, noCalls), [{ text: 'api:Weather:' }]);
  assert.deepEqual(await completions('api:weather:po', ['Weather'], catalog, undefined, noCalls),
    [{ text: 'api:Weather:POST:' }]);
  assert.deepEqual(await completions('api:de', ['Weather'], catalog, undefined, noCalls), [{ text: 'api:DELETE:' }]);
  assert.deepEqual(await completions('api:weather:dt', ['Weather'], catalog, undefined, noCalls),
    [{ text: 'api:Weather:dto:' }]);
});

test('keeps the endpoint identity and uses the exact route for browser expansion', () => {
  const endpoint: Endpoint = { identity: { alias: 'weather', method: 'GET', path: '/api/alerts/{id}', operationId: 'GetAlert' },
    generation: { supported: true, diagnostics: [] }, tags: [] };
  assert.equal(endpointAbbreviation(endpoint, 'csharp-inline'), 'api:weather:GET:/api/alerts/{id}:csharp-inline');
});

test('keeps method completions when a loaded alias is also an HTTP method', async () => {
  const endpoint: Endpoint = { identity: { alias: 'catalog', method: 'GET', path: '/dto', operationId: 'dto' },
    generation: { supported: true, diagnostics: [] }, tags: [] };
  const call: Call = async method => (method === 'schema/search' ? {
    schemas: [{ alias: 'GET', name: 'csharp-service', types: ['object'] }]
  } : { suggestions: [{ abbreviation: 'api:catalog:GET:dto:csharp-service', endpoint }] }) as never;
  const result = await completions('api:GET:dto:csharp-service', ['GET'], {
    templates: ['csharp-service'], defaultTemplate: 'csharp-service'
  }, undefined, call);
  assert.deepEqual(result.map(item => item.text), [
    'api:GET:dto:csharp-service:model', 'api:catalog:GET:dto:csharp-service'
  ]);
});
