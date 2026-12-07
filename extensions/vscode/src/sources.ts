
import { realpath, stat } from 'node:fs/promises';
import { isAbsolute, relative, resolve, sep } from 'node:path';
import { ClientError } from './backend';

export interface LocalSpec { alias: string; path: string; folder?: string }
export interface RemoteSpec { alias: string; url: string }
export type Spec = LocalSpec | RemoteSpec;

export function aliasKey(alias: string): string {
  return alias.toLowerCase();
}

export function validAlias(alias: string): boolean {
  return alias.length > 0 && !/[:\s\p{Cc}]/u.test(alias);
}

export async function localPath(spec: LocalSpec): Promise<string> {
  const { path, folder } = spec;
  if (/^(?:[\\/]{2}|file:)|:\/\//iu.test(path) || (!folder && !isAbsolute(path))) {
    throw new ClientError('Choose a local specification file.');
  }
  try {
    const target = await realpath(folder ? resolve(folder, path) : path);
    if (/^[\\/]{2}/u.test(target) || !(await stat(target)).isFile()) {
      throw new ClientError('Choose a local specification file.');
    }
    if (folder) {
      const root = await realpath(folder);
      const rel = relative(root, target);
      if (rel === '..' || rel.startsWith('..' + sep) || isAbsolute(rel)) {
        throw new ClientError('A configured specification is outside its workspace folder.');
      }
    }
    return target;
  } catch (error) {
    if (error instanceof ClientError) {
      throw error;
    }
    throw new ClientError('Could not open a local specification. Check its path and permissions.');
  }
}

export function remoteUrl(value: string): URL {
  try {
    const url = new URL(value);
    if (!/^https:\/\//iu.test(value) || /[?#\s\\]/u.test(value) ||
        value.slice('https://'.length).split('/')[0]?.includes('@') ||
        url.username || url.password || url.protocol !== 'https:') {
      throw new Error();
    }
    return url;
  } catch {
    throw new ClientError('Enter an absolute HTTPS URL without credentials, a query string, or a fragment.');
  }
}
