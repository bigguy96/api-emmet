import { createHash } from 'node:crypto';
import { cp, readFile, readdir } from 'node:fs/promises';
import { join } from 'node:path';

export async function publication(folder) {
  const props = await readFile(join(folder, 'Stage.props'), 'utf8');
  const name = props.match(/<Stage>\$\(MSBuildThisFileDirectory\)(stage-[\w]+)\\<\/Stage>/u)?.[1];
  if (!name) throw Error('Run Visual Studio staging first');
  return join(folder, name);
}

export async function digestList(folder) {
  const lines = [];
  for (const entry of await readdir(folder, { recursive: true, withFileTypes: true })) {
    if (entry.isDirectory()) continue;
    if (!entry.isFile()) throw Error('Unexpected link in publication');
    const path = join(entry.parentPath, entry.name);
    const digest = createHash('sha256').update(await readFile(path)).digest('hex');
    lines.push(digest + ' ' + path.slice(folder.length + 1).replaceAll('\\', '/'));
  }
  return lines.sort().join('\n');
}

export async function copyPublication(folder, destination) {
  const source = await publication(folder);
  for (const name of ['backend', 'ThirdPartyNotices']) {
    await cp(join(source, name), join(destination, name), { recursive: true });
  }
  const expected = await readFile(join(source, 'backend.sha256'), 'utf8');
  if (!expected || await digestList(join(destination, 'backend')) !== expected) {
    throw Error('Canonical backend inventory mismatch');
  }
}
