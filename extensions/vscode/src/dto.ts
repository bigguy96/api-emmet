import * as vscode from 'vscode';
import { dtoSettings } from './profiles';
import { ClientError, RequestCanceled } from './backend';
import { endpointAbbreviation } from './editor-model';
import { insert } from './editor-edit';
import { saveGeneratedFiles, validateGeneratedFiles } from './dto-files';
import { inspect as inspectEndpoint } from './browser';
import { pickGenerationOptions } from './generation';
import type { ApiSession } from './session';
import type { Diagnostic, DtoOptions, DtoResult, Endpoint, Schema, Selection } from './protocol';

interface SchemaItem extends vscode.QuickPickItem { schema: Schema }
type Progress = <T>(title: string, task: (signal: AbortSignal) => Promise<T>) => Thenable<T>;
type Preview = (extension: string, title: string, content: string) => Promise<void>;

export function dtoCommands(
  register: (id: string, handler: () => Promise<void>) => void, client: ApiSession,
  selectEndpoint: () => Promise<Endpoint | undefined>, progress: Progress, preview: Preview,
  diagnostics: (items: readonly Diagnostic[]) => void, selection: () => Promise<Selection>
): void {
  const inspect = async (schema: Schema) => {
    const details = await progress('Inspecting schema', signal => client.request('schema/inspect',
      { alias: schema.alias, schema: schema.key }, signal));
    await preview('.json', 'Schema', JSON.stringify(details, null, 2));
  };
  register('browseSchemas', async () => {
    const schema = await pickSchema(client);
    if (schema) { await inspect(schema); }
  });
  register('inspectSchema', async () => {
    const schema = await pickSchema(client);
    if (schema) { await inspect(schema); }
  });
  const run = async (select: () => Promise<((options: DtoOptions, signal: AbortSignal) => Promise<DtoResult>) | undefined>) => {
    const editor = vscode.window.activeTextEditor;
    const target = editor?.document.languageId === 'csharp' && !editor.document.getText().trim()
      ? { editor, version: editor.document.version } : undefined;
    const generate = await select();
    if (!generate) { return; }
    const layout = await vscode.window.showQuickPick([
      { label: 'Single C# file', value: 'singleFile' as const },
      { label: 'Separate C# files', value: 'multipleFiles' as const }
    ], { title: 'API Emmet: DTO Output Layout' });
    if (!layout) { return; }
    const selected = await selection();
    const result = await progress('Generating C# DTOs', signal => generate(
      { ...dtoSettings(), selection: selected, namespace: dtoNamespace(), layout: layout.value }, signal));
    diagnostics(result.diagnostics);
    validateGeneratedFiles(result.files);
    if (!result.files.length) { return; }
    for (;;) {
      const action = await vscode.window.showQuickPick([
        'Preview generated code', 'Save to an output directory',
        ...(target && result.files.length === 1 ? ['Insert into original C# editor'] : [])
      ], { title: 'API Emmet: Generated DTO Files' });
      if (action === 'Preview generated code') {
        const item = result.files.length === 1 ? result.files[0] :
          (await vscode.window.showQuickPick(result.files.map(file => ({ label: file.fileName, file })),
            { title: 'API Emmet: Preview Generated File' }))?.file;
        if (item) { await preview('.cs', item.fileName.slice(0, -3), item.code); }
      } else if (action === 'Save to an output directory') {
        const [directory] = await vscode.window.showOpenDialog({
          title: 'Select a local DTO output directory', canSelectFiles: false, canSelectFolders: true
        }) ?? [];
        if (directory?.scheme === 'file') {
          const saved = await saveGeneratedFiles(directory.fsPath, result.files, async conflicts =>
            await vscode.window.showWarningMessage('Overwrite existing DTO files?',
              { modal: true, detail: conflicts.join('\n') }, 'Overwrite') === 'Overwrite',
          () => vscode.workspace.isTrusted);
          if (saved) {
            void vscode.window.showInformationMessage(`API Emmet wrote ${result.files.length} C# file(s).`);
            return;
          }
        }
      } else if (action === 'Insert into original C# editor' && target) {
        if (target.editor.document.isClosed || target.editor.document.version !== target.version) {
          throw new ClientError('The original document changed. Run generation again from that editor.');
        }
        const destination = await vscode.window.showTextDocument(target.editor.document, target.editor.viewColumn);
        const position = new vscode.Position(0, 0);
        await insert(destination, new vscode.Range(position, destination.document.positionAt(destination.document.getText().length)),
          target.version, result.files[0]!.code);
        return;
      } else {
        return;
      }
    }
  };
  register('generateDto', () => run(async () => {
    const schema = await pickSchema(client);
    if (schema) {
      return (options, signal) => client.request('schema/generate', { alias: schema.alias, schema: schema.key, options }, signal);
    }
  }));
  const endpoint = (includeMethod: boolean) => run(async () => {
    const selected = await selectEndpoint();
    if (!selected) { return; }
    const scope = includeMethod ? 'all' : (await vscode.window.showQuickPick([
      { label: 'Request and responses', value: 'all' as const },
      { label: 'Request only', value: 'request' as const },
      { label: 'Responses only', value: 'response' as const }
    ], { title: 'API Emmet: Endpoint DTO Scope' }))?.value;
    if (scope) {
      const abbreviation = endpointAbbreviation(selected, 'csharp-service');
      const generationOptions = includeMethod && client.authenticationGeneration ? await pickGenerationOptions(
        await progress('Reading header and authentication options', signal => inspectEndpoint(client, selected, signal))
      ) : undefined;
      if (generationOptions === null) { return; }
      return (options, signal) => client.request('schema/generateDependencies',
        { abbreviation, options, scope, includeMethod, generationOptions }, signal);
    }
  });
  register('generateEndpointDtos', () => endpoint(false));
  register('generateMethodWithDtos', () => endpoint(true));
  register('generateAllDtos', () => run(async () => {
    const { apis } = await progress('Reading loaded APIs', signal => client.request('api/list', undefined, signal));
    if (!apis.length) { throw new ClientError('Load a specification first.'); }
    const api = await vscode.window.showQuickPick(apis.map(item => ({ label: item.alias, description: item.title })),
      { title: 'API Emmet: Select API' });
    if (api) {
      return (options, signal) => client.request('schema/generateAll', { alias: api.label, options }, signal);
    }
  }));
}

export function dtoNamespace(): string {
  return vscode.workspace.getConfiguration('apiEmmet').get<string>('dtoNamespace', 'ApiEmmet.Generated');
}

function pickSchema(client: ApiSession): Promise<Schema | undefined> {
  const picker = vscode.window.createQuickPick<SchemaItem>();
  picker.title = 'API Emmet: Select Schema';
  picker.placeholder = 'Search schema names across loaded APIs';
  let pending: AbortController | undefined;
  let timer: ReturnType<typeof setTimeout> | undefined;
  return new Promise((resolve, reject) => {
    let selected: Schema | undefined;
    let failure: unknown;
    const update = (query: string) => {
      pending?.abort();
      clearTimeout(timer);
      const search = new AbortController();
      pending = search;
      picker.busy = true;
      picker.items = [];
      timer = setTimeout(async () => {
        try {
          const page = await client.request(query ? 'schema/search' : 'schema/list', { query, limit: 100 }, search.signal);
          if (!search.signal.aborted) {
            picker.items = page.schemas.map(schema => ({ label: schema.name, description: schema.alias,
              detail: schema.description ?? schema.types.join(', '), alwaysShow: true, schema }));
            picker.placeholder = page.schemas.length ? 'Search schema names across loaded APIs' : 'No matching schemas';
          }
        } catch (error) {
          if (!(error instanceof RequestCanceled) && !search.signal.aborted) {
            failure = error;
            picker.hide();
          }
        } finally {
          if (!search.signal.aborted) { picker.busy = false; }
        }
      }, query ? 150 : 0);
    };
    const listeners = [picker.onDidChangeValue(update), picker.onDidAccept(() => {
      selected = picker.selectedItems[0]?.schema;
      if (selected) { picker.hide(); }
    }), picker.onDidHide(() => {
      pending?.abort();
      clearTimeout(timer);
      for (const listener of listeners) { listener.dispose(); }
      picker.dispose();
      if (failure) { reject(failure); } else { resolve(selected); }
    })];
    update('');
    picker.show();
  });
}
