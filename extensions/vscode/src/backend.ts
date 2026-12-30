
import { spawn, type ChildProcessWithoutNullStreams } from 'node:child_process';
import { stat } from 'node:fs/promises';
import { isAbsolute } from 'node:path';
import { Transform, type TransformCallback } from 'node:stream';
import {
  CancellationTokenSource, createMessageConnection, type Message, type MessageConnection, ParameterStructures,
  ResponseError, StreamMessageReader, StreamMessageWriter
} from 'vscode-jsonrpc/node';
import type { Call, Diagnostic, DtoOptions, GenerationOptions } from './protocol';

export class ClientError extends Error {
  constructor(message: string, readonly diagnostics: readonly Diagnostic[] = []) {
    super(message);
  }
}

export class RequestCanceled extends Error {}
export type Log = (message: string) => void;
const protocolVersion = 1;
const catalogMutations = new Set(['api/load', 'api/reload', 'api/unload']);

interface ConnectionOptions {
  allowRemote: boolean;
  timeoutMs: number;
  log: Log;
  onLost: () => void;
  signal?: AbortSignal;
}

export function launchArguments(path: string, allowRemote: boolean): { command: string; args: string[] } {
  if (!isAbsolute(path) || /^[\\/]{2}/u.test(path)) {
    throw new ClientError('Set apiEmmet.backendPath in User Settings to an absolute local path.');
  }
  const dll = path.toLowerCase().endsWith('.dll');
  if (process.platform === 'win32' && !dll && !path.toLowerCase().endsWith('.exe')) {
    throw new ClientError('Choose a backend .dll or .exe file.');
  }
  const args = dll ? [path] : [];
  if (allowRemote) {
    args.push('--allow-remote');
  }
  return { command: dll ? 'dotnet' : path, args };
}

// Inspect framing before vscode-jsonrpc starts accumulating a response body.
class ResponseGuard extends Transform {
  private readonly header = Buffer.alloc(4096);
  private used = 0;
  private remaining = 0;

  override _transform(data: Buffer, _: BufferEncoding, done: TransformCallback): void {
    let offset = 0;
    while (offset < data.length) {
      if (this.remaining) {
        const size = Math.min(data.length - offset, this.remaining);
        this.push(data.subarray(offset, offset + size));
        offset += size;
        this.remaining -= size;
        continue;
      }
      if (this.used === this.header.length) {
        return done(new Error('Oversize RPC header'));
      }
      this.header[this.used++] = data[offset++]!;
      if (this.used < 4 || this.header.readUInt32BE(this.used - 4) !== 0x0d0a0d0a) {
        continue;
      }
      const lines = this.header.toString('latin1', 0, this.used - 4).split('\r\n');
      const lengths = lines.filter(line => /^Content-Length:/iu.test(line));
      const match = /^Content-Length:[ \t]*(\d+)[ \t]*$/iu.exec(lengths[0] ?? '');
      if (lengths.length !== 1 || !match || !lines.every(line => /^[\w-]+:[\t -~]+$/u.test(line)) ||
          Number(match[1]) < 1 || Number(match[1]) > 16 * 1024 * 1024) {
        return done(new Error('Invalid RPC frame'));
      }
      this.remaining = Number(match[1]);
      this.push(Buffer.from(this.header.subarray(0, this.used)));
      this.used = 0;
    }
    done();
  }
}

// vscode-jsonrpc 8 rethrows a failed write inside an async Promise executor.
// Retire the connection instead. Disposal rejects every registered request,
// including queued requests whose callers already canceled their local wait.
class BackendWriter extends StreamMessageWriter {
  constructor(child: ChildProcessWithoutNullStreams, private readonly fail: () => void) {
    super(child.stdin);
  }

  override async write(message: Message): Promise<void> {
    try {
      await super.write(message);
    } catch {
      this.fail();
    }
  }
}

export class Backend {
  private outstanding = 0;
  private readonly connection: MessageConnection;
  private readonly exited: Promise<void>;
  private readonly disconnect: () => void;
  private stopping = false;
  private closed = false;
  private supportsDtos = false;
  private supportsAuthentication = false;
  private supportsProfiles = false;
  private messageLimit = 1024 * 1024;

  private constructor(
    private readonly child: ChildProcessWithoutNullStreams, private readonly timeoutMs: number,
    log: Log, onLost: () => void
  ) {
    this.exited = new Promise(resolve => child.once('close', () => resolve()));
    const guarded = new ResponseGuard();
    this.connection = createMessageConnection(
      new StreamMessageReader(guarded), new BackendWriter(child, () => this.disconnect())
    );

    // A configured executable controls its own stderr. Keep its free-form text out of logs.
    let reportedStderr = false;
    child.stderr.on('data', () => {
      if (!reportedStderr) {
        reportedStderr = true;
        log('The backend wrote to stderr. Backend text was omitted from this log.');
      }
    });
    this.disconnect = () => {
      if (this.closed) {
        return;
      }
      this.closed = true;
      this.connection.dispose();
      if (!this.stopping) {
        child.kill();
        log('The backend connection closed unexpectedly.');
        onLost();
      }
    };
    child.once('error', this.disconnect);
    child.stdout.once('error', this.disconnect);
    guarded.once('error', this.disconnect);
    guarded.once('end', this.disconnect);
    child.stdout.pipe(guarded);
    child.once('close', this.disconnect);
    this.connection.onClose(this.disconnect);
    this.connection.onError(() => {
      log('A backend protocol transport error occurred.');
      this.disconnect();
    });
    this.connection.listen();
  }

  static async start(options: ConnectionOptions & { path: string; cwd: string }): Promise<Backend> {
    const { path, cwd } = options;
    const { command, args } = launchArguments(path, options.allowRemote);
    const file = await stat(path).catch(() => undefined);
    if (!file?.isFile()) {
      throw new ClientError('The API Emmet backend file was not found. Build the backend or check apiEmmet.backendPath.');
    }
    if (options.signal?.aborted) {
      throw new RequestCanceled();
    }
    const child = spawn(command, args, { cwd, shell: false, windowsHide: true, stdio: 'pipe' });
    return Backend.initialize(child, options);
  }

  static async initialize(child: ChildProcessWithoutNullStreams, options: ConnectionOptions): Promise<Backend> {
    const { allowRemote, timeoutMs, log, onLost, signal } = options;
    const backend = new Backend(child, timeoutMs, log, onLost);
    try {
      const result = await backend.request('initialize', { protocolVersion }, signal);
      if (result.protocolVersion !== protocolVersion || result.capabilities?.remoteLoading !== allowRemote) {
        throw new ClientError('The backend is incompatible with API Emmet protocol version 1 or its loading policy.');
      }
      backend.supportsProfiles = result.capabilities.generationProfiles === true && result.capabilities.templatePacks === true;
      backend.messageLimit = result.capabilities.maxMessageBytes ?? backend.messageLimit;
      backend.supportsDtos = result.capabilities.dtoGeneration === true;
      backend.supportsAuthentication = result.capabilities.authenticationGeneration === true;
      log('Backend initialized with API Emmet protocol version 1.');
      return backend;
    } catch (error) {
      await backend.stop();
      throw error;
    }
  }

  get alive(): boolean {
    return !this.closed && !this.stopping;
  }

  get pid(): number | undefined {
    return this.child.pid;
  }

  get dtoGeneration(): boolean {
    return this.supportsDtos;
  }

  get authenticationGeneration(): boolean {
    return this.supportsAuthentication;
  }

  readonly request: Call = (method, params, signal) => {
    if (!this.alive) {
      return Promise.reject(new ClientError('The backend stopped. Retry the command to reconnect.'));
    }
    if (!this.supportsProfiles) {
      const input = params as { generationOptions?: GenerationOptions; dtoOptions?: DtoOptions; options?: DtoOptions } | undefined;
      const selections = [input?.generationOptions?.selection, input?.dtoOptions?.selection, input?.options?.selection];
      if (method.startsWith('profile/') || method.startsWith('template/') && method !== 'template/list' ||
          selections.some(s => s && (s.profile || s.pack || s.serializer || s.directories?.length || Object.keys(s.options ?? {}).length))) {
        return Promise.reject(new ClientError('Update the API Emmet backend to use generation profiles and template packs.'));
      }
    }
    // Oversize frames close the transport and discard the entire backend catalog.
    if (params && Buffer.byteLength(JSON.stringify(params)) + method.length + 96 > this.messageLimit) {
      return Promise.reject(new ClientError('Request exceeds the backend message limit. Reduce the input or select a profile explicitly.'));
    }
    return this.send(method, params, this.timeoutMs, signal);
  };

  private async send<R>(
    method: string, params: object | undefined, timeoutMs: number, signal?: AbortSignal
  ): Promise<R> {
    if (signal?.aborted) {
      throw new RequestCanceled();
    }
    // Canceled reads can outlive the caller if the peer never responds.
    if (this.outstanding >= 128) {
      this.disconnect();
      throw new ClientError('Too many unanswered backend requests. Reconnect and retry.');
    }
    const token = new CancellationTokenSource();
    const mutation = catalogMutations.has(method);
    let rejectWait: (reason: Error) => void = () => {};
    const interrupted = new Promise<never>((_, reject) => { rejectWait = reject; });
    const abort = () => {
      token.cancel();
      // A successful catalog commit may race cancellation. Record the server's outcome.
      if (!mutation) {
        rejectWait(new RequestCanceled());
      }
    };
    signal?.addEventListener('abort', abort, { once: true });
    const timer = setTimeout(() => {
      rejectWait(new ClientError('The API Emmet request timed out.'));
      token.cancel();
      this.disconnect();
    }, timeoutMs);
    try {
      const response = params === undefined
        ? this.connection.sendRequest<R>(method, token.token)
        : this.connection.sendRequest<R>(method, ParameterStructures.byName, params, token.token);
      this.outstanding++;
      return await Promise.race([response.finally(() => { this.outstanding--; }), interrupted]);
    } catch (error) {
      if (error instanceof ClientError || error instanceof RequestCanceled) {
        throw error;
      }
      if (mutation && (!(error instanceof ResponseError) || ![-32800, -32602, -32000].includes(error.code))) {
        this.disconnect();
      }
      if (error instanceof ResponseError && error.code === -32800) {
        throw new RequestCanceled();
      }
      if (error instanceof ResponseError && error.code === -32000) {
        const data = error.data as { diagnostics?: Diagnostic[] } | undefined;
        throw new ClientError(error.message, Array.isArray(data?.diagnostics) ? data.diagnostics : []);
      }
      throw new ClientError(this.closed || error instanceof ResponseError && error.code < -32000 && error.code > -32100
        ? 'Could not reach the API Emmet backend. Check the installation or retry the command.'
        : 'The backend could not process the request. Check the backend version and request input.');
    } finally {
      clearTimeout(timer);
      signal?.removeEventListener('abort', abort);
      token.dispose();
    }
  }

  async stop(): Promise<void> {
    if (this.stopping) {
      return this.exited;
    }
    this.stopping = true;
    if (!this.closed) {
      try {
        await this.send('shutdown', undefined, 1500);
      } catch {
        // A process that cannot acknowledge shutdown is closed below.
      }
    }
    this.child.stdin.end();
    const timer = setTimeout(() => this.child.kill(), 750);
    try {
      await this.exited;
    } finally {
      clearTimeout(timer);
      this.connection.dispose();
    }
  }
}
