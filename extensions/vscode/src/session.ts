
import { Backend, ClientError, RequestCanceled, type Log } from './backend';
import type { ApiSummary, Call, Diagnostic, TemplateList } from './protocol';
import { aliasKey, localPath, remoteUrl, validAlias, type LocalSpec, type Spec } from './sources';

type Status = 'idle' | 'starting' | 'ready' | 'stopped';
interface Options {
  trusted(): boolean;
  localSpecs(): LocalSpec[];
  backendPath(): string;
  timeoutMs(): number;
  cwd: string;
  log: Log;
  changed(status: Status, count: number): void;
}

interface Loaded {
  api: ApiSummary;
  source: Spec;
  canonical: string;
}

export class ApiSession {
  private backend?: Backend;
  private starting?: Promise<Backend>;
  private disconnecting?: Promise<void>;
  private startupFailures: ClientError[] = [];
  private allowRemote = false;
  private readonly lifetime = new AbortController();
  private readonly records = new Map<string, Loaded>();
  private readonly manualLocals = new Map<string, LocalSpec>();
  private readonly suppressed = new Set<string>();
  private mutations: Promise<unknown> = Promise.resolve();
  private templateCache?: { backend: Backend; result: Promise<TemplateList> };

  constructor(private readonly options: Options) {}

  get apis(): ApiSummary[] {
    return this.backend?.alive ? Array.from(this.records.values(), ({ api }) => api) : [];
  }

  get dtoGeneration(): boolean {
    return this.backend?.alive === true && this.backend.dtoGeneration;
  }

  get authenticationGeneration(): boolean {
    return this.backend?.alive === true && this.backend.authenticationGeneration;
  }

  private requireTrust(): void {
    if (!this.options.trusted()) {
      throw new ClientError('Trust this workspace before using API Emmet.');
    }
    if (this.lifetime.signal.aborted) {
      throw new RequestCanceled();
    }
  }

  async ready(signal?: AbortSignal): Promise<Backend> {
    this.requireTrust();
    if (this.disconnecting) {
      await waitFor(this.disconnecting, signal);
      this.requireTrust();
    }
    if (signal?.aborted) {
      throw new RequestCanceled();
    }
    if (!this.starting && !this.backend?.alive) {
      this.starting = this.connect().finally(() => { this.starting = undefined; });
    }
    return waitFor(this.starting ?? Promise.resolve(this.backend!), signal);
  }

  private async connect(): Promise<Backend> {
    if (Array.from(this.records.values()).some(({ source }) => 'url' in source)) {
      this.options.log('Remote specifications require authorization to load into a new backend process.');
    }
    this.options.changed('starting', 0);
    let backend: Backend | undefined;
    try {
      backend = await Backend.start({
        path: this.options.backendPath(), cwd: this.options.cwd, timeoutMs: this.options.timeoutMs(),
        allowRemote: this.allowRemote, signal: this.lifetime.signal, log: this.options.log,
        onLost: () => this.options.changed('stopped', 0)
      });
      const restored = new Map<string, Loaded>();
      const failures: ClientError[] = [];
      for (const [key, source] of this.localSources()) {
        try {
          this.requireTrust();
          const record = await this.loadInto(backend, source, this.lifetime.signal);
          restored.set(key, record.record);
          this.logDiagnostics(record.diagnostics);
        } catch (error) {
          if (error instanceof RequestCanceled || !backend.alive) {
            throw error;
          }
          failures.push(error instanceof ClientError ? error : new ClientError('A local specification could not be restored.'));
          this.options.log('A local specification could not be restored. Check its path and validate the OpenAPI document.');
        }
      }
      if (!backend.alive) {
        throw new ClientError('The backend stopped during startup. Retry the command.');
      }
      this.records.clear();
      for (const [key, record] of restored) {
        this.records.set(key, record);
      }
      this.backend = backend;
      this.startupFailures = failures;
      this.options.changed('ready', this.records.size);
      return backend;
    } catch (error) {
      await backend?.stop();
      this.options.changed('stopped', 0);
      throw error;
    }
  }

  readonly request: Call = async (method, params, signal) => {
    const backend = await this.ready(signal);
    this.requireTrust();
    if (method.startsWith('schema/') && !backend.dtoGeneration) {
      throw new ClientError('The configured API Emmet backend does not support DTO generation. Update the backend.');
    }
    return backend.request(method, params, signal);
  };

  async templates(signal?: AbortSignal): Promise<TemplateList> {
    const backend = await this.ready(signal);
    this.requireTrust();
    if (this.templateCache?.backend !== backend) {
      const result = backend.request('template/list', undefined, this.lifetime.signal).catch(error => {
        if (this.templateCache?.result === result) {
          this.templateCache = undefined;
        }
        throw error;
      });
      this.templateCache = { backend, result };
    }
    return waitFor(this.templateCache.result, signal);
  }

  load(source: Spec, authorize: (url: URL) => Promise<boolean>, signal?: AbortSignal):
    Promise<{ api: ApiSummary; diagnostics: Diagnostic[] }> {
    return this.exclusive(async () => {
      this.requireTrust();
      if (!validAlias(source.alias)) {
        throw new ClientError('Choose an alias without spaces, control characters, or colons.');
      }
      const key = aliasKey(source.alias);
      const url = 'url' in source ? remoteUrl(source.url) : undefined;
      if (url && !await authorize(url)) {
        throw new RequestCanceled();
      }
      this.requireTrust();
      if (signal?.aborted) {
        throw new RequestCanceled();
      }
      if (this.backend?.alive && this.records.has(key)) {
        throw new ClientError('That alias is already loaded. Unload it or choose a different alias.');
      }
      if (url && !this.allowRemote) {
        this.allowRemote = true;
        await this.disconnect();
      }
      const backend = await this.ready(signal);
      if (this.records.has(key)) {
        throw new ClientError('That alias is already loaded. Unload it or choose a different alias.');
      }
      const loaded = await this.loadInto(backend, source, signal);
      this.records.set(key, loaded.record);
      if ('path' in source) {
        this.manualLocals.set(key, source);
      } else {
        this.manualLocals.delete(key);
      }
      this.suppressed.delete(key);
      this.options.changed('ready', this.records.size);
      this.logDiagnostics(loaded.diagnostics);
      return { api: loaded.record.api, diagnostics: loaded.diagnostics };
    });
  }

  refresh(authorize: (url: URL) => Promise<boolean>, signal?: AbortSignal):
    Promise<{ reloaded: number; added: number; skipped: number; failures: ClientError[] }> {
    return this.exclusive(async () => {
      const hadConnection = this.backend?.alive === true;
      const backend = await this.ready(signal);
      const result = { reloaded: 0, added: 0, skipped: 0, failures: [] as ClientError[] };
      if (!hadConnection) {
        return { ...result, added: this.records.size, failures: this.startupFailures };
      }
      const attempt = async (operation: () => Promise<void>) => {
        this.requireTrust();
        if (signal?.aborted) {
          throw new RequestCanceled();
        }
        try {
          await operation();
        } catch (error) {
          if (!(error instanceof ClientError) || !backend.alive) {
            throw error;
          }
          result.failures.push(error);
        }
      };

      for (const [key, record] of this.records) {
        await attempt(async () => {
          if ('url' in record.source) {
            if (!await authorize(remoteUrl(record.source.url))) {
              result.skipped++;
              return;
            }
          } else if (await localPath(record.source) !== record.canonical) {
            throw new ClientError('A specification now resolves to a different file. Unload and load it again.');
          }
          this.requireTrust();
          const { api, diagnostics } = await backend.request('api/reload', { alias: record.api.alias }, signal);
          this.records.set(key, { ...record, api });
          this.logDiagnostics(diagnostics);
          result.reloaded++;
        });
      }
      for (const [key, source] of this.localSources()) {
        if (this.records.has(key)) {
          continue;
        }
        await attempt(async () => {
          const loaded = await this.loadInto(backend, source, signal);
          this.records.set(key, loaded.record);
          this.logDiagnostics(loaded.diagnostics);
          result.added++;
        });
      }
      this.options.changed('ready', this.records.size);
      return result;
    });
  }

  unload(alias: string): Promise<void> {
    return this.exclusive(async () => {
      await this.request('api/unload', { alias });
      const key = aliasKey(alias);
      this.records.delete(key);
      this.manualLocals.delete(key);
      this.suppressed.add(key);
      this.options.changed('ready', this.records.size);
    });
  }

  restart(): Promise<void> {
    return this.exclusive(async () => {
      this.requireTrust();
      this.allowRemote = false;
      await this.disconnect();
      await this.ready();
    });
  }

  async dispose(): Promise<void> {
    this.lifetime.abort();
    await this.disconnect();
  }

  private disconnect(): Promise<void> {
    this.disconnecting ??= this.closeBackend().finally(() => { this.disconnecting = undefined; });
    return this.disconnecting;
  }

  private async closeBackend(): Promise<void> {
    await this.starting?.catch(() => undefined);
    const backend = this.backend;
    this.backend = undefined;
    this.templateCache = undefined;
    await backend?.stop();
    this.options.changed('idle', 0);
  }

  private localSources(): Map<string, LocalSpec> {
    const sources = new Map(this.manualLocals);
    for (const source of this.options.localSpecs()) {
      const key = aliasKey(source.alias);
      if (!this.suppressed.has(key) && !sources.has(key)) {
        sources.set(key, source);
      }
    }
    return sources;
  }

  private async loadInto(backend: Backend, source: Spec, signal?: AbortSignal):
    Promise<{ record: Loaded; diagnostics: Diagnostic[] }> {
    if (!validAlias(source.alias)) {
      throw new ClientError('Choose an alias without spaces, control characters, or colons.');
    }
    const canonical = 'path' in source ? await localPath(source) : remoteUrl(source.url).href;
    this.requireTrust();
    const { api, diagnostics } = await backend.request('api/load',
      'path' in source ? { alias: source.alias, path: canonical } : { alias: source.alias, url: canonical }, signal);
    return { record: { api, source, canonical }, diagnostics };
  }

  private exclusive<T>(operation: () => Promise<T>): Promise<T> {
    const result = this.mutations.then(operation);
    this.mutations = result.catch(() => undefined);
    return result;
  }

  private logDiagnostics(diagnostics: Diagnostic[]): void {
    if (diagnostics.length) {
      this.options.log('Specification loading returned ' + diagnostics.length + ' diagnostic(s).');
    }
  }
}

async function waitFor<T>(pending: Promise<T>, signal?: AbortSignal): Promise<T> {
  if (!signal) {
    return pending;
  }
  let cancel: () => void = () => {};
  const interrupted = new Promise<never>((_, reject) => {
    cancel = () => reject(new RequestCanceled());
    signal.addEventListener('abort', cancel, { once: true });
    if (signal.aborted) {
      cancel();
    }
  });
  try {
    return await Promise.race([pending, interrupted]);
  } finally {
    signal.removeEventListener('abort', cancel);
  }
}
