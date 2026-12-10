
import * as vscode from 'vscode';
import { type ApiSession } from './session';
import type { ApiSummary, Endpoint, EndpointDetails } from './protocol';
import { RequestCanceled } from './backend';

export function apiItem(api: ApiSummary) {
  return {
    label: api.alias,
    description: api.endpointCount + ' operations',
    detail: api.title + ' · ' + (api.sourceKind === 'file' ? 'Local file' : 'Remote URL'),
    api
  };
}

interface EndpointItem extends vscode.QuickPickItem {
  endpoint: Endpoint;
}

export function pickEndpoint(session: ApiSession, alias: string | undefined): Promise<Endpoint | undefined> {
  const picker = vscode.window.createQuickPick<EndpointItem>();
  picker.title = 'API Emmet: Browse Endpoints';
  picker.placeholder = 'Search by operation ID or path';
  let pending: AbortController | undefined;
  let timer: ReturnType<typeof setTimeout> | undefined;
  return new Promise((resolve, reject) => {
    let selected: Endpoint | undefined;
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
          const response = query.trim()
            ? await session.request('endpoint/search', { alias, query: query.trim(), limit: 100 }, search.signal)
            : await session.request('endpoint/list', { alias, limit: 100 }, search.signal);
          if (!search.signal.aborted) {
            picker.items = response.endpoints.map(endpoint => ({
              label: endpoint.identity.method + ' ' + endpoint.identity.path,
              description: [endpoint.identity.alias, endpoint.identity.operationId, endpoint.upload ? 'File upload' : undefined,
                endpoint.download ? 'File download' : undefined].filter(Boolean).join(' · '),
              detail: endpoint.summary ?? (endpoint.generation.supported ? undefined : 'C# generation unavailable'),
              alwaysShow: true,
              endpoint
            }));
            picker.placeholder = response.endpoints.length ? 'Search by operation ID or path' : 'No matching operations';
          }
        } catch (error) {
          if (!(error instanceof RequestCanceled) && !search.signal.aborted) {
            failure = error;
            picker.hide();
          }
        } finally {
          if (!search.signal.aborted) {
            picker.busy = false;
          }
        }
      }, query ? 150 : 0);
    };

    const listeners = [
      picker.onDidChangeValue(update),
      picker.onDidAccept(() => {
        selected = picker.selectedItems[0]?.endpoint;
        if (selected) {
          picker.hide();
        }
      }),
      picker.onDidHide(() => {
        pending?.abort();
        clearTimeout(timer);
        for (const listener of listeners) {
          listener.dispose();
        }
        picker.dispose();
        if (failure) {
          reject(failure);
        } else {
          resolve(selected);
        }
      })
    ];
    update('');
    picker.show();
  });
}

export function inspect(session: ApiSession, endpoint: Endpoint, signal?: AbortSignal): Promise<EndpointDetails> {
  const { alias, method, path } = endpoint.identity;
  return session.request('endpoint/inspect', { alias, method, path }, signal);
}
