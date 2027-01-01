import { createHash } from 'node:crypto';
import yauzl from 'yauzl';

export const sha = bytes => createHash('sha256').update(bytes).digest('hex');

export async function archiveFiles(path, metadata = []) {
  const files = Object.create(null);
  const seen = new Set();
  const zip = await new Promise((done, fail) => yauzl.open(path,
    { lazyEntries: true, strictFileNames: true }, (error, value) => error ? fail(error) : done(value)));
  try {
    await new Promise((done, fail) => {
      zip.on('error', fail);
      zip.on('end', done);
      zip.on('entry', entry => {
        const name = entry.fileName;
        const key = name.toLowerCase();
        if (seen.has(key) || /[:%]|(^|\/)\.|[. ](\/|$)|\/\/|\/$/u.test(name)) {
          fail(Error('Invalid or conflicting entry ' + name));
          return;
        }
        seen.add(key);
        metadata.push([name, entry.lastModFileDate, entry.lastModFileTime, entry.compressedSize, entry.externalFileAttributes]);
        zip.openReadStream(entry, (error, stream) => {
          if (error) return fail(error);
          const hash = createHash('sha256');
          stream.on('error', fail);
          stream.on('data', chunk => hash.update(chunk));
          stream.on('end', () => {
            files[name] = hash.digest('hex');
            zip.readEntry();
          });
        });
      });
      zip.readEntry();
    });
  } finally {
    zip.close();
  }
  return files;
}
