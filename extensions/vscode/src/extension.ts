
import { basename, extname } from 'node:path';
import * as vscode from 'vscode';
import { ClientError, RequestCanceled } from './backend';
import { apiItem, inspect, pickEndpoint } from './browser';
import { backendPath, configuredSpecs, timeoutMs } from './configuration';
import { dtoCommands, dtoNamespace } from './dto';
import { expandAt, insert } from './editor-edit';
import { abbreviationAt, completions, endpointAbbreviation } from './editor-model';
import { pickGenerationOptions } from './generation';
import type { Diagnostic, Endpoint } from './protocol';
import { dtoSettings, profileCommands } from './profiles';
import { ApiSession } from './session';
import { remoteUrl, validAlias, type LocalSpec, type Spec } from './sources';

const prefix = 'apiEmmet.';
const previewScheme = 'api-emmet-preview';
const templateKey = 'apiEmmet.selectedTemplate';
let session: ApiSession | undefined;

export function activate(context: vscode.ExtensionContext): void {
  const output = vscode.window.createOutputChannel('API Emmet');
  const log = (message: string) => output.appendLine(message);
  const status = vscode.window.createStatusBarItem(vscode.StatusBarAlignment.Left);
  status.command = prefix + 'browseEndpoints';
  status.tooltip = 'Browse API Emmet endpoints and loaded specifications';
  status.text = '$(plug) API Emmet: idle';
  status.show();
  context.subscriptions.push(output, status);

  const specs = () => configuredSpecs(log);
  const client = new ApiSession({
    trusted: () => vscode.workspace.isTrusted,
    localSpecs: () => specs().filter((spec): spec is LocalSpec => 'path' in spec),
    backendPath: () => backendPath(context),
    timeoutMs,
    cwd: context.extensionPath,
    log,
    changed: (state, count) => {
      status.text = state === 'ready' ? '$(plug) API Emmet: ' + count + (count === 1 ? ' API' : ' APIs')
        : state === 'starting' ? '$(loading~spin) API Emmet: starting'
        : '$(plug) API Emmet: ' + state;
    }
  });
  session = client;
  const previews = new Map<string, string>();
  let nextPreview = 0;
  context.subscriptions.push(
    vscode.workspace.registerTextDocumentContentProvider(previewScheme, {
      provideTextDocumentContent: uri => previews.get(uri.toString()) ?? ''
    }),
    vscode.workspace.onDidCloseTextDocument(document => previews.delete(document.uri.toString()))
  );

  const openPreview = async (extension: string, title: string, content: string) => {
    const uri = vscode.Uri.from({ scheme: previewScheme, path: '/' + title + '-' + ++nextPreview + extension });
    previews.set(uri.toString(), content);
    try {
      const document = await vscode.workspace.openTextDocument(uri);
      await vscode.window.showTextDocument(document, { preview: true });
    } catch (error) {
      previews.delete(uri.toString());
      throw error;
    }
  };

  const showDiagnostics = (diagnostics: readonly Diagnostic[]) => {
    if (diagnostics.length) {
      log('The backend returned ' + diagnostics.length + ' diagnostic(s).');
      const first = diagnostics[0]!;
      void vscode.window.showWarningMessage('API Emmet: ' + diagnosticText(first));
    }
  };

  const offerSupport = (files: readonly { fileName: string; code: string }[] | undefined) => {
    const support = files?.[0];
    if (support) {
      void vscode.window.showInformationMessage('This code uses ' + support.fileName + '.', 'Preview Support File')
        .then(action => {
          if (action === 'Preview Support File') {
            void openPreview('.cs', 'Transfer-Support', support.code).catch(report);
          }
        });
    }
  };

  const report = (error: unknown) => {
    if (error instanceof RequestCanceled || error instanceof vscode.CancellationError) {
      return;
    }
    log('An API Emmet command did not complete.');
    const message = error instanceof ClientError ? error.message : 'The command could not complete. Check API Emmet output.';
    const diagnostics = error instanceof ClientError ? error.diagnostics : [];
    void vscode.window.showErrorMessage(
      'API Emmet: ' + [message, ...diagnostics.slice(0, 2).map(diagnosticText)].join(' ')
    );
  };

  const register = (id: string, handler: () => unknown | Promise<unknown>) => {
    context.subscriptions.push(vscode.commands.registerCommand(prefix + id, async () => {
      try {
        if (id !== 'showOutput' && !vscode.workspace.isTrusted) {
          throw new ClientError('Trust this workspace before using API Emmet.');
        }
        await handler();
      } catch (error) {
        report(error);
      }
    }));
  };

  const chooseTemplate = async () => {
    const catalog = await client.templates();
    const current = selectedTemplate(context);
    const item = await vscode.window.showQuickPick(catalog.templates.map(template => ({
      label: template, description: template === (current ?? catalog.defaultTemplate) ? 'Current' : undefined
    })), { title: 'API Emmet: Select Template' });
    return item?.label;
  };

  register('showOutput', () => output.show());
  register('loadSpecification', async () => {
    const kind = await vscode.window.showQuickPick(['Local file', 'Remote HTTPS URL'], {
      title: 'API Emmet: Load Specification'
    });
    if (!kind) {
      return;
    }
    let source: Spec | undefined;
    if (kind === 'Local file') {
      const editor = vscode.window.activeTextEditor;
      const folder = editor && vscode.workspace.getWorkspaceFolder(editor.document.uri);
      const [file] = await vscode.window.showOpenDialog({
        title: 'OpenAPI JSON or YAML',
        canSelectMany: false,
        defaultUri: folder?.uri,
        filters: { OpenAPI: ['json', 'yaml', 'yml'] }
      }) ?? [];
      if (file?.scheme === 'file') {
        const suggested = basename(file.fsPath, extname(file.fsPath)).replace(/[:\s\p{Cc}]+/gu, '-');
        const alias = await readAlias(suggested);
        if (alias) {
          source = { alias, path: file.fsPath };
        }
      }
    } else {
      const configured = specs().filter(spec => 'url' in spec);
      const option = await vscode.window.showQuickPick(
        [{ label: 'Enter an HTTPS URL', source: undefined }, ...configured.map(spec => ({
          label: spec.alias, description: 'Configured HTTPS specification', source: spec
        }))],
        { title: 'API Emmet: Select Remote Specification' }
      );
      if (!option) {
        return;
      }
      source = option.source;
      if (!source) {
        const url = await vscode.window.showInputBox({
          title: 'API Emmet: Enter Specification URL',
          prompt: 'Use HTTPS without credentials, query strings or fragments',
          validateInput: value => {
            try {
              remoteUrl(value);
              return undefined;
            } catch {
              return 'Enter an absolute HTTPS URL without credentials, a query, or a fragment.';
            }
          }
        });
        const alias = url && await readAlias();
        if (url && alias) {
          source = { alias, url };
        }
      }
    }

    if (source) {
      const selected = source;
      const { api, diagnostics } = await progress('Loading OpenAPI specification', signal =>
        client.load(selected, authorize, signal));
      showDiagnostics(diagnostics);
      void vscode.window.showInformationMessage('API Emmet loaded ' + api.alias + ' with ' + api.endpointCount + ' operations.');
    }
  });

  register('reloadSpecifications', async () => {
    const result = await progress('Reloading OpenAPI specifications', signal => client.refresh(authorize, signal));
    for (const failure of result.failures) {
      report(failure);
    }
    void vscode.window.showInformationMessage('API Emmet: ' + result.reloaded + ' reloaded, ' + result.added
      + ' added, ' + result.skipped + ' skipped, ' + result.failures.length + ' failed.');
  });

  register('unloadSpecification', async () => {
    const { apis } = await progress('Reading loaded APIs', signal => client.request('api/list', undefined, signal));
    if (!apis.length) {
      throw new ClientError('Load a specification first.');
    }
    const selected = await vscode.window.showQuickPick(apis.map(apiItem), { title: 'API Emmet: Unload Specification' });
    if (selected) {
      await client.unload(selected.api.alias);
      void vscode.window.showInformationMessage('API Emmet unloaded ' + selected.api.alias + '.');
    }
  });

  const selectEndpoint = async () => {
    const { apis } = await progress('Reading loaded APIs', signal => client.request('api/list', undefined, signal));
    if (!apis.length) {
      throw new ClientError('Load a specification first.');
    }
    const picked = await vscode.window.showQuickPick([{ label: 'All APIs', api: undefined }, ...apis.map(apiItem)], {
      title: 'API Emmet: Loaded Specifications'
    });
    return picked ? pickEndpoint(client, picked.api?.alias) : undefined;
  };

  const showEndpoint = async (endpoint: Endpoint) => {
    const details = await progress('Reading endpoint details', signal => inspect(client, endpoint, signal));
    await openPreview('.json', 'Endpoint', JSON.stringify(details, null, 2));
  };

  const selection = profileCommands(context, client, register, openPreview);
  dtoCommands(register, client, selectEndpoint, progress, openPreview, showDiagnostics, selection);
  register('previewGeneratedCode', async () => {
    const endpoint = await selectEndpoint();
    if (!endpoint) { return; }
    const template = await chooseTemplate();
    if (!template) { return; }
    const options = await pickGenerationOptions(await inspect(client, endpoint, new AbortController().signal));
    if (!options) { return; }
    const result = await client.request('template/preview', {
      abbreviation: endpointAbbreviation(endpoint, template), generationOptions: { ...options, selection: await selection() }
    });
    await openPreview('.cs', 'Generated', result.code);
    offerSupport(result.supportFiles);
    showDiagnostics(result.diagnostics);
  });

  register('inspectEndpoint', async () => {
    const endpoint = await selectEndpoint();
    if (endpoint) {
      await showEndpoint(endpoint);
    }
  });

  register('browseEndpoints', async () => {
    const editor = vscode.window.activeTextEditor;
    const target = editor?.document.languageId === 'csharp'
      ? { editor, version: editor.document.version, position: editor.selection.active } : undefined;
    const endpoint = await selectEndpoint();
    if (!endpoint) {
      return;
    }
    const action = await vscode.window.showQuickPick(
      ['Inspect Endpoint', ...(endpoint.generation.supported || client.authenticationGeneration ? ['Preview Generated Code'] : []),
        ...(!endpoint.generation.supported ? ['Show Generation Diagnostics'] : [])],
      { title: endpoint.identity.method + ' ' + endpoint.identity.path }
    );
    if (action === 'Inspect Endpoint') {
      await showEndpoint(endpoint);
    } else if (action === 'Show Generation Diagnostics') {
      await openPreview('.txt', 'Generation-Diagnostics',
        endpoint.generation.diagnostics.map(diagnosticText).join('\n'));
    } else if (action === 'Preview Generated Code') {
      const template = await chooseTemplate();
      if (!template) {
        return;
      }
      const generationOptions = client.authenticationGeneration ? await pickGenerationOptions(
        await progress('Reading header and authentication options', signal => inspect(client, endpoint, signal))
      ) : undefined;
      if (generationOptions === null) { return; }
      const selected = await selection();
      const result = await progress('Generating C#', signal => client.request('abbreviation/expand', {
        abbreviation: endpointAbbreviation(endpoint, template), generationOptions: { ...generationOptions, selection: selected }
      }, signal));
      await openPreview('.cs', 'Generated', result.code);
      showDiagnostics(result.diagnostics);
      offerSupport(result.supportFiles);
      if (target && await vscode.window.showInformationMessage(
        'Insert the previewed code at the original C# cursor?', { modal: true }, 'Insert Code') === 'Insert Code') {
        if (target.editor.document.isClosed || target.editor.document.version !== target.version) {
          throw new ClientError('The original document changed. Preview the code again from that editor.');
        }
        const destination = await vscode.window.showTextDocument(target.editor.document, target.editor.viewColumn);
        const range = new vscode.Range(target.position, target.position);
        await insert(destination, range, target.version, result.code);
      }
    }
  });

  register('selectTemplate', async () => {
    const template = await chooseTemplate();
    if (template) {
      await context.workspaceState.update(templateKey, template);
      void vscode.window.showInformationMessage('API Emmet selected ' + template + '.');
    }
  });

  register('restartBackend', async () => {
    await vscode.window.withProgress({ location: vscode.ProgressLocation.Notification, title: 'API Emmet: Restarting backend' },
      () => client.restart());
    void vscode.window.showInformationMessage('API Emmet backend ready. Remote specifications can be loaded again with approval.');
  });

  const expand = async (editor: vscode.TextEditor, range: vscode.Range, abbreviation: string) => {
    const result = await expandAt(editor, range, abbreviation, editorSignal => progress('Expanding abbreviation', async signal => {
      const selected = await selection();
      const template = abbreviation.split(':').length === 3 ? selectedTemplate(context) : undefined;
      const parts = abbreviation.split(':');
      const wantsDtos = parts.length === 5 && parts[2]?.toLowerCase() === 'dto' || parts.length === 6 &&
        parts[5]?.toLowerCase() === 'with-dtos';
      return client.request('abbreviation/expand', { abbreviation, template,
        generationOptions: { selection: selected },
        dtoOptions: wantsDtos ? { ...dtoSettings(), selection: selected, namespace: dtoNamespace(), layout: 'singleFile' } : undefined
      }, AbortSignal.any([signal, editorSignal]));
    }));
    showDiagnostics(result.diagnostics);
    offerSupport(result.supportFiles);
  };

  register('expandAbbreviation', async () => {
    const editor = vscode.window.activeTextEditor;
    if (!editor || editor.document.languageId !== 'csharp' || editor.selections.length !== 1) {
      throw new ClientError('Place a single cursor on an API Emmet abbreviation in a C# editor.');
    }
    const position = editor.selection.active;
    const span = abbreviationAt(editor.document.lineAt(position.line).text, position.character);
    if (!span) {
      throw new ClientError('Place the cursor on an abbreviation beginning with api:.');
    }
    await expand(editor, new vscode.Range(position.line, span.start, position.line, span.end), span.text);
  });

  context.subscriptions.push(vscode.commands.registerCommand(prefix + 'acceptCompletion', async (
    uri: string, line: number, start: number, text: string
  ) => {
    const editor = vscode.window.activeTextEditor;
    if (!vscode.workspace.isTrusted || !editor || editor.document.languageId !== 'csharp' || editor.selections.length !== 1 ||
        editor.document.uri.toString() !== uri || !Number.isSafeInteger(line) || line < 0 ||
        line >= editor.document.lineCount || !Number.isSafeInteger(start) || start < 0 || typeof text !== 'string') {
      return;
    }
    const range = new vscode.Range(line, start, line, start + text.length);
    if (editor.document.getText(range) === text && /^api:/iu.test(text)) {
      try {
        await expand(editor, range, text);
      } catch (error) {
        report(error);
      }
    }
  }));

  registerCompletions(context, client);
  const updateContext = () => {
    const editor = vscode.window.activeTextEditor;
    const cursor = editor?.selection.active;
    const active = vscode.workspace.isTrusted && editor?.document.languageId === 'csharp' && cursor
      && !!abbreviationAt(editor.document.lineAt(cursor.line).text, cursor.character);
    void vscode.commands.executeCommand('setContext', prefix + 'hasAbbreviation', !!active);
  };
  context.subscriptions.push(
    vscode.window.onDidChangeActiveTextEditor(updateContext),
    vscode.window.onDidChangeTextEditorSelection(updateContext),
    vscode.workspace.onDidChangeTextDocument(updateContext),
    vscode.workspace.onDidGrantWorkspaceTrust(updateContext)
  );
  updateContext();
}

export async function deactivate(): Promise<void> {
  const client = session;
  session = undefined;
  await client?.dispose();
}

function registerCompletions(context: vscode.ExtensionContext, client: ApiSession): void {
  type Item = vscode.CompletionItem & { endpoint?: Endpoint };
  const provider: vscode.CompletionItemProvider<Item> = {
    async provideCompletionItems(document, position, token) {
      const span = abbreviationAt(document.lineAt(position.line).text, position.character);
      const editor = vscode.window.activeTextEditor;
      if (!span || !vscode.workspace.isTrusted || token.isCancellationRequested ||
          (editor?.document === document && editor.selections.length !== 1)) {
        return undefined;
      }
      const typed = span.text.slice(0, position.character - span.start);
      const version = document.version;
      return withAbort(token, async signal => {
        try {
          const templates = await client.templates(signal);
          const matches = await completions(typed, client.apis.map(api => api.alias), templates, selectedTemplate(context),
            client.request, signal, client.dtoGeneration);
          if (signal.aborted || document.version !== version || document.isClosed) {
            return undefined;
          }
          return new vscode.CompletionList(matches.map((match, index): Item => {
            const item: Item = new vscode.CompletionItem(match.text,
              match.endpoint ? vscode.CompletionItemKind.Method : vscode.CompletionItemKind.Value);
            item.range = new vscode.Range(position.line, span.start, position.line, span.end);
            item.insertText = match.text;
            item.filterText = typed + ' ' + match.text;
            item.sortText = 'api-emmet-' + index.toString().padStart(3, '0');
            item.endpoint = match.endpoint;
            item.detail = match.description;
            if (match.endpoint) {
              const { identity, summary, generation } = match.endpoint;
              item.detail = [identity.method + ' ' + identity.path, summary, generation.diagnostics[0]?.message]
                .filter(Boolean).join(' · ');
            }
            if (match.finish) {
              item.command = { command: prefix + 'acceptCompletion', title: 'Expand API Emmet Completion',
                arguments: [document.uri.toString(), position.line, span.start, match.text] };
            } else if (!match.endpoint) {
              item.command = { command: 'editor.action.triggerSuggest', title: 'Continue API Emmet Completion' };
            }
            return item;
          }), true);
        } catch {
          // Background completion stays quiet. An explicit command can report the problem.
          return undefined;
        }
      });
    },
    async resolveCompletionItem(item, token) {
      const endpoint = item.endpoint;
      if (endpoint && vscode.workspace.isTrusted && !token.isCancellationRequested) {
        try {
          const details = await withAbort(token, signal => inspect(client, endpoint, signal));
          item.documentation = details.description ?? endpoint.summary;
        } catch {
          // Keep the original method and route when details cannot be retrieved.
        }
      }
      return item;
    }
  };
  context.subscriptions.push(vscode.languages.registerCompletionItemProvider({ language: 'csharp' }, provider, ':'));
}

function selectedTemplate(context: vscode.ExtensionContext): string | undefined {
  return context.workspaceState.get(templateKey);
}

function diagnosticText(diagnostic: Diagnostic): string {
  return diagnostic.message + (diagnostic.pointer ? ' (' + diagnostic.pointer + ')' : '');
}

function readAlias(value?: string): Thenable<string | undefined> {
  return vscode.window.showInputBox({ title: 'API Emmet: Specification Alias', value,
    validateInput: alias => validAlias(alias) ? undefined : 'Use an alias without whitespace, control characters, or colons.'
  });
}

async function authorize(url: URL): Promise<boolean> {
  return vscode.workspace.isTrusted && await vscode.window.showWarningMessage(
    'Download an OpenAPI specification from ' + url.origin + '?',
    { modal: true, detail: 'Confirm that you trust this destination. The server will fetch the exact URL without following redirects.' },
    'Allow Download'
  ) === 'Allow Download';
}

function progress<T>(title: string, task: (signal: AbortSignal) => Promise<T>): Thenable<T> {
  return vscode.window.withProgress({ location: vscode.ProgressLocation.Notification, title: 'API Emmet: ' + title,
    cancellable: true }, (_, token) => withAbort(token, task));
}

async function withAbort<T>(token: vscode.CancellationToken, task: (signal: AbortSignal) => Promise<T>): Promise<T> {
  const abort = new AbortController();
  const subscription = token.onCancellationRequested(() => abort.abort());
  if (token.isCancellationRequested) {
    abort.abort();
  }
  try {
    return await task(abort.signal);
  } finally {
    subscription.dispose();
  }
}
