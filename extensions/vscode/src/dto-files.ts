import { lstat, open, realpath, type FileHandle } from 'node:fs/promises';
import { join } from 'node:path';
import { ClientError } from './backend';
import type { GeneratedFile } from './protocol';

export function validateGeneratedFiles(files: readonly GeneratedFile[]): void {
  const seen = new Set<string>();
  for (const file of files) {
    const key = file.fileName.toLowerCase();
    if (!/^[A-Za-z_][A-Za-z0-9_]{0,127}\.cs$/u.test(file.fileName) ||
        /^(?:con|prn|aux|nul|com[0-9]|lpt[0-9])\.cs$/iu.test(file.fileName) || seen.has(key)) {
      throw new ClientError('The backend returned unsafe or duplicate C# filenames.');
    }
    seen.add(key);
  }
}

export async function saveGeneratedFiles(
  directory: string, files: readonly GeneratedFile[],
  confirm: (conflicts: string[]) => PromiseLike<boolean>, trusted: () => boolean
): Promise<boolean> {
  validateGeneratedFiles(files);
  if (!trusted()) {
    throw new ClientError('Trust this workspace before writing DTO files.');
  }
  const root = await realpath(directory);
  const approved = await lstat(root, { bigint: true });
  if (!approved.isDirectory()) {
    throw new ClientError('Select a local output directory.');
  }
  const outputs = await Promise.all(files.map(async file => {
    const path = join(root, file.fileName);
    const existing = await statIfPresent(path);
    if (existing && !existing.isFile()) {
      throw new ClientError('An output path already exists as a link, directory, or other special file.');
    }
    return { file, path, existing };
  }));
  const conflicts = outputs.filter(item => item.existing).map(item => item.file.fileName);
  if (conflicts.length && !await confirm(conflicts)) {
    return false;
  }
  try {
    for (const { file, path, existing } of outputs) {
      const currentRoot = await lstat(root, { bigint: true });
      if (!currentRoot.isDirectory() || currentRoot.dev !== approved.dev || currentRoot.ino !== approved.ino ||
          currentRoot.birthtimeNs !== approved.birthtimeNs || await realpath(directory) !== root || !trusted()) {
        throw new ClientError('The output directory or workspace trust changed. Run generation again.');
      }
      let handle: FileHandle | undefined;
      try {
        handle = await open(path, existing ? 'r+' : 'wx');
        if (existing) {
          const actual = await handle.stat({ bigint: true });
          const current = await statIfPresent(path);
          if (!current?.isFile() || !actual.isFile() || actual.ino !== existing.ino || actual.dev !== existing.dev ||
              actual.mtimeNs !== existing.mtimeNs || actual.size !== existing.size ||
              actual.ino !== current.ino || actual.dev !== current.dev || actual.nlink !== 1n) {
            throw new ClientError('A conflicting output changed or has multiple links. Choose another directory.');
          }
        }
        if (!trusted()) {
          throw new ClientError('Workspace trust changed. Run generation again.');
        }
        await handle.writeFile(file.code, 'utf8');
        if (existing) {
          await handle.truncate(Buffer.byteLength(file.code, 'utf8'));
        }
      } finally {
        await handle?.close();
      }
    }
  } catch (error) {
    if (error instanceof ClientError) { throw error; }
    throw new ClientError('Could not write all DTO files. Check the destination for conflicts and permissions.');
  }
  return true;
}

async function statIfPresent(path: string) {
  try {
    return await lstat(path, { bigint: true });
  } catch (error) {
    if ((error as NodeJS.ErrnoException).code !== 'ENOENT') { throw error; }
    return undefined;
  }
}
