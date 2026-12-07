
import { dirname, join } from 'node:path';
import * as vscode from 'vscode';
import { ClientError } from './backend';
import { validAlias, type Spec } from './sources';

export function backendPath(context: vscode.ExtensionContext): string {
  const configured = vscode.workspace.getConfiguration('apiEmmet').inspect<string>('backendPath')?.globalValue;
  if (typeof configured === 'string' && configured.trim()) {
    return configured.trim();
  }
  if (context.extensionMode !== vscode.ExtensionMode.Production) {
    return join(context.extensionPath, '..', '..', 'src', 'ApiEmmet.Server', 'bin', 'Debug', 'net10.0', 'ApiEmmet.Server.dll');
  }
  throw new ClientError('Set apiEmmet.backendPath in User Settings to a trusted API Emmet server installation.');
}

export function timeoutMs(): number {
  const configured = vscode.workspace.getConfiguration('apiEmmet').get<number>('requestTimeoutMs', 20_000);
  return Number.isInteger(configured) && configured >= 1_000 && configured <= 120_000 ? configured : 20_000;
}

export function configuredSpecs(log: (message: string) => void): Spec[] {
  if (!vscode.workspace.isTrusted) {
    return [];
  }
  const specs: Spec[] = [];
  const folders = (vscode.workspace.workspaceFolders ?? []).filter(folder => folder.uri.scheme === 'file');
  const addEntries = (entries: unknown, folder?: string) => {
    if (!Array.isArray(entries)) {
      return;
    }
    for (const row of entries) {
      if (typeof row !== 'object' || row === null || typeof row.alias !== 'string' || !validAlias(row.alias) ||
          (typeof row.path === 'string') === (typeof row.url === 'string')) {
        log('An API Emmet specification setting has an invalid alias or source.');
      } else if (typeof row.path === 'string' && folder) {
        specs.push({ alias: row.alias, path: row.path, folder });
      } else if (typeof row.url === 'string') {
        specs.push({ alias: row.alias, url: row.url });
      } else {
        log('A configured local specification needs a filesystem workspace folder.');
      }
    }
  };
  // Folder entries take precedence over workspace entries with the same alias.
  for (const folder of folders) {
    const entry = vscode.workspace.getConfiguration('apiEmmet', folder.uri).inspect('specifications');
    addEntries(entry?.workspaceFolderValue, folder.uri.fsPath);
  }
  const workspaceFile = vscode.workspace.workspaceFile;
  const workspaceBase = folders.length === 1 ? folders[0]!.uri.fsPath
    : workspaceFile?.scheme === 'file' ? dirname(workspaceFile.fsPath) : undefined;
  addEntries(vscode.workspace.getConfiguration('apiEmmet').inspect('specifications')?.workspaceValue, workspaceBase);
  const seen = new Set<string>();
  return specs.filter(spec => {
    const key = spec.alias.toLowerCase();
    if (seen.has(key)) {
      log('A duplicate configured API alias was ignored. Use unique aliases across workspace folders.');
      return false;
    }
    seen.add(key);
    return true;
  });
}
