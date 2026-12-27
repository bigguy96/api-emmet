import { mkdir, readFile, stat, writeFile } from 'node:fs/promises';
import { dirname, isAbsolute, join, relative } from 'node:path';
import * as vscode from 'vscode';
import { ClientError, RequestCanceled } from './backend';
import type { DtoOptions, Selection } from './protocol';
import { localPath } from './sources';
import type { ApiSession } from './session';

const config = () => vscode.workspace.getConfiguration('apiEmmet');
const approved = new Set<string>();

async function directories(): Promise<string[]> {
  if (!vscode.workspace.isTrusted) { throw new RequestCanceled(); }
  const setting = config().inspect<string[]>('templateDirectories');
  const workspace = setting?.workspaceValue ?? [];
  const user = setting?.globalValue ?? [];
  if (![...workspace, ...user].every(path => typeof path === 'string' && isAbsolute(path))) {
    throw new ClientError('Configure absolute template pack directories.');
  }
  const key = JSON.stringify(workspace);
  if (workspace.length && !approved.has(key)) {
    const choice = await vscode.window.showWarningMessage('Allow workspace templates for this session?', {
      modal: true, detail: workspace.join('\n') + '\nTemplates can change generated source. Review it before use.'
    }, 'Allow Templates');
    if (!choice || !vscode.workspace.isTrusted) { throw new RequestCanceled(); }
    approved.add(key);
  }
  return [...new Set([...user, ...workspace])];
}

async function pickProfile(client: ApiSession, title = 'Select Generation Profile') {
  const profiles = await client.request('profile/list', undefined);
  return vscode.window.showQuickPick(profiles.map(p => ({
    label: p.displayName, description: p.id, detail: [...p.references, ...p.dependencies].join(', ')
  })), { title });
}

async function detect(client: ApiSession): Promise<string> {
  const uri = vscode.window.activeTextEditor?.document.uri;
  const folder = uri && vscode.workspace.getWorkspaceFolder(uri);
  if (uri?.scheme === 'file' && folder) {
    const files = await vscode.workspace.findFiles(new vscode.RelativePattern(folder, '**/*.csproj'),
      '**/{obj,bin,node_modules,.git}/**', 33);
    if (files.length <= 32) {
      const projects: string[] = [];
      let total = 0;
      for (const file of files) {
        const local = await localPath({ alias: 'project', folder: folder.uri.fsPath, path: file.fsPath });
        const path = relative(dirname(file.fsPath), uri.fsPath);
        const size = (await stat(local)).size;
        total += size;
        if (size > 524288 || total > 1048576) { projects.length = 0; break; }
        const xml = await readFile(local, 'utf8');
        // Include every ancestor and explicit linked document. Never choose by proximity alone.
        if (!path.startsWith('..') || xml.replaceAll('\\', '/').includes(path.replaceAll('\\', '/'))) {
          projects.push(xml);
        }
      }
      if (projects.length && Buffer.byteLength(JSON.stringify({ projects })) < 1024 * 1024 - 256) {
        const result = await client.request('profile/detect', { projects });
        if (result.suggested) { return result.suggested; }
        if (result.diagnostics.length) { void vscode.window.showWarningMessage(result.diagnostics.join(' ')); }
      }
    }
  }
  const chosen = await pickProfile(client, 'Project target is ambiguous. Select a profile for this generation.');
  if (!chosen) { throw new RequestCanceled(); }
  return chosen.description;
}

export function dtoSettings(): DtoOptions {
  return {
    naming: config().get<DtoOptions['naming']>('dtoNaming'),
    suffix: config().get<string>('dtoSuffix'),
    collection: config().get<DtoOptions['collection']>('dtoCollection'),
    xmlDocumentation: config().get<boolean>('dtoDocumentation')
  };
}

export function profileCommands(context: vscode.ExtensionContext, client: ApiSession,
  register: (id: string, action: () => Promise<void>) => void,
  preview: (extension: string, title: string, content: string) => Promise<void>) {
  const status = vscode.window.createStatusBarItem(vscode.StatusBarAlignment.Left);
  status.command = 'apiEmmet.selectGenerationProfile';
  const update = () => {
    status.text = '$(code) ' + (config().get<string>('generationProfile') ||
      (config().get('detectFramework') ? 'Auto' : 'csharp-net10'));
    if (vscode.workspace.isTrusted && vscode.window.activeTextEditor?.document.languageId === 'csharp') {
      status.show();
    } else { status.hide(); }
  };
  context.subscriptions.push(status, vscode.window.onDidChangeActiveTextEditor(update),
    vscode.workspace.onDidChangeConfiguration(update), vscode.workspace.onDidGrantWorkspaceTrust(update));
  update();
  const save = (name: string, value: string) => config().update(name, value,
    vscode.workspace.workspaceFolders ? vscode.ConfigurationTarget.Workspace : vscode.ConfigurationTarget.Global);
  register('selectGenerationProfile', async () => {
    const choice = await pickProfile(client);
    if (choice) { await save('generationProfile', choice.description); }
  });

  const catalog = async (method: 'template/packs' | 'template/validate' | 'template/reload') => {
    const result = await client.request(method, { directories: await directories() });
    if (result.diagnostics.length) {
      await preview('.txt', 'Template-Diagnostics', result.diagnostics.join('\n'));
      throw new ClientError('Template validation failed. See Template Diagnostics.');
    }
    return result.packs;
  };
  register('validateCustomTemplates', async () => {
    const packs = await catalog('template/validate');
    void vscode.window.showInformationMessage(packs.length + ' packs passed template validation. Generated C# was not compiled.');
  });
  register('reloadTemplates', async () => {
    const packs = await catalog('template/reload');
    void vscode.window.showInformationMessage('Reloaded ' + packs.length + ' packs.');
  });
  for (const id of ['selectTemplatePack', 'browseTemplates', 'inspectTemplate']) {
    register(id, async () => {
      const packs = await catalog('template/packs');
      const item = await vscode.window.showQuickPick(packs.map(({ manifest, directory }) => ({
        label: manifest.id, description: manifest.profiles.join(', '), detail: manifest.description, manifest, directory
      })), { title: 'API Emmet Template Packs' });
      if (!item) { return; }
      if (id === 'selectTemplatePack') { await save('templatePack', item.label); }
      else { await preview('.json', 'Template', JSON.stringify(item, null, 2)); }
    });
  }
  register('createCustomTemplatePack', async () => {
    const profile = await pickProfile(client, 'Copy a built-in pack');
    if (!profile) { return; }
    const id = await vscode.window.showInputBox({ title: 'New template pack identifier' });
    if (!id) { return; }
    const parent = (await vscode.window.showOpenDialog({ canSelectFolders: true, canSelectFiles: false,
      openLabel: 'Create ' + id + ' here' }))?.[0];
    if (parent?.scheme !== 'file') { return; }
    const files = await client.request('template/scaffold', { id, profile: profile.description });
    if (!/^[\w-]+$/.test(id) || Object.keys(files).some(name => !/^(?:[\w-]+\/)*[\w-]+\.(sbn|json)$/.test(name))) {
      throw new ClientError('Invalid scaffold path.');
    }
    const root = join(parent.fsPath, id);
    if (!vscode.workspace.isTrusted) { throw new RequestCanceled(); }
    try { await mkdir(root); }
    catch { throw new ClientError('Choose a new writable pack directory. Existing folders are never replaced.'); }
    for (const [name, source] of Object.entries(files)) {
      const path = join(root, name);
      await mkdir(dirname(path), { recursive: true });
      await writeFile(path, source, { flag: 'wx' });
    }
    void vscode.window.showInformationMessage('Add ' + root + ' to apiEmmet.templateDirectories to enable it.');
  });
  return async (): Promise<Selection> => {
    const profile = config().get<string>('generationProfile') ||
      (config().get('detectFramework') ? await detect(client) : undefined);
    const paths = await directories();
    status.text = '$(code) ' + (profile || 'csharp-net10');
    return { profile, pack: config().get<string>('templatePack') || undefined,
      serializer: config().get<string>('serializer') || undefined, directories: paths,
      options: config().get<Record<string, string>>('templateOptions') };
  };
}
