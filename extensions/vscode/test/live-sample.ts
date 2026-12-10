
import { spawn } from 'node:child_process';
import { join, resolve } from 'node:path';

export const repository = resolve(__dirname, '../../../..');
export const serverDll = join(repository, 'src', 'ApiEmmet.Server', 'bin', 'Debug', 'net10.0', 'ApiEmmet.Server.dll');

export async function startSample(document: 'v1' | 'transfers' = 'v1'): Promise<{ spec: string; stop(): Promise<void> }> {
  const sample = join(repository, 'samples', 'SampleApi', 'bin', 'Debug', 'net10.0', 'SampleApi.dll');
  const child = spawn('dotnet', [sample, '--urls', 'http://127.0.0.1:0'], {
    cwd: repository, shell: false, windowsHide: true, stdio: 'pipe',
    env: { ...process.env, ASPNETCORE_ENVIRONMENT: 'Development', DOTNET_ENVIRONMENT: 'Development' }
  });
  const exited = new Promise<void>(resolve => { child.once('close', () => resolve()); });
  const stop = async () => {
    child.kill();
    await exited;
  };
  child.stderr.resume();
  try {
    const origin = await new Promise<string>((resolve, reject) => {
      let output = '';
      const timer = setTimeout(() => reject(new Error('SampleApi did not start in time.')), 45_000);
      child.once('error', error => { clearTimeout(timer); reject(error); });
      child.once('exit', () => { clearTimeout(timer); reject(new Error('SampleApi exited before publishing its address.')); });
      child.stdout.setEncoding('utf8').on('data', (chunk: string) => {
        output = (output + chunk).slice(-4096);
        const address = /Now listening on: (http:\/\/127\.0\.0\.1:\d+)\s/u.exec(output)?.[1];
        if (address) {
          clearTimeout(timer);
          resolve(address);
        }
      });
    });
    const response = await fetch(origin + '/openapi/' + document + '.json', { redirect: 'error', signal: AbortSignal.timeout(30_000) });
    if (!response.ok) {
      throw new Error('SampleApi returned HTTP ' + response.status + ' for its OpenAPI document.');
    }
    return { spec: await response.text(), stop };
  } catch (error) {
    await stop();
    throw error;
  }
}
