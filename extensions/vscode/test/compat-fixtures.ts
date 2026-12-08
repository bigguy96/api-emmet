
import { readFile } from 'node:fs/promises';
import { join, resolve } from 'node:path';

export const compatibilityRoot = resolve(__dirname, '../../../../tests/ApiEmmet.UnitTests/Fixtures/Compatibility');
export interface Fixture {
  alias: string;
  file: string;
  version: string;
  operations: {
    method: string;
    path: string;
    id: string | null;
    supported: boolean;
    diagnostic?: string;
  }[];
}

export async function compatibilityFixtures(): Promise<Fixture[]> {
  return JSON.parse(await readFile(join(compatibilityRoot, 'manifest.json'), 'utf8')) as Fixture[];
}

export const timetableOperationCount = 2_000;
export function timetableSpecification(): string {
  const paths = Object.fromEntries(Array.from({ length: timetableOperationCount }, (_, index) => [
    '/departures/' + index,
    { get: { operationId: 'departure_' + index, responses: {
      '200': { description: 'Available', content: { 'application/json': { schema: { type: 'boolean' } } } }
    } } }
  ]));
  return JSON.stringify({ openapi: '3.1.0', info: { title: 'Transit Timetable', version: '1' }, paths });
}
