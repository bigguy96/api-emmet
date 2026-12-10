import * as vscode from 'vscode';
import type { AuthenticationAlternative, AuthenticationStrategy, EndpointDetails, GenerationOptions, MediaDetails } from './protocol';

const strategies: Record<AuthenticationStrategy, { label: string; detail: string }> = {
  requestCallback: { label: 'Request callback', detail: 'The application configures each request (default).' },
  httpClientHandler: { label: 'Configured HttpClient or handler', detail: 'The application supplies the transport and authentication.' },
  credentialProvider: { label: 'Credential provider', detail: 'Generate request authentication with a redirect-disabled HTTPS client.' }
};

export function alternativeLabel(alternative: AuthenticationAlternative, index: number): string {
  const requirements = alternative.requirements.map(requirement =>
    requirement.schemeId + (requirement.scopes.length ? ' [' + requirement.scopes.join(', ') + ']' : ''));
  return String(alternative.index ?? index) + ' · ' + (requirements.join(' + ') || 'Anonymous');
}

export async function pickGenerationOptions(details: EndpointDetails): Promise<GenerationOptions | null> {
  const options: GenerationOptions = {};
  if (!await pickTransferOptions(details, options)) { return null; }
  if (details.parameters.some(parameter => parameter.location === 'header' && !parameter.required)) {
    const headers = await vscode.window.showQuickPick([
      { label: 'Include optional headers', include: true },
      { label: 'Generate required headers only', include: false }
    ], { title: 'API Emmet: Header Parameters' });
    if (!headers) { return null; }
    options.includeOptionalHeaders = headers.include;
  }

  if (!details.authentication.some(alternative => alternative.requirements.length > 0)) {
    return options;
  }
  const available: readonly AuthenticationStrategy[] = details.authenticationStrategies ?? ['requestCallback'];
  const modes = available.map(authentication =>
    ({ ...strategies[authentication], authentication }));
  const selected = await vscode.window.showQuickPick(modes, { title: 'API Emmet: Authentication Strategy' });
  if (!selected) { return null; }
  options.authentication = selected.authentication;
  if (selected.authentication === 'credentialProvider' && details.authentication.length > 1) {
    const selection = await vscode.window.showQuickPick(details.authentication.map((alternative, index) => ({
      label: alternativeLabel(alternative, index), index: alternative.index ?? index,
      detail: alternative.diagnostics?.map(item => item.message).join(' ')
    })), { title: 'API Emmet: Authentication Alternative' });
    if (!selection) { return null; }
    options.authenticationAlternative = selection.index;
  }
  return options;
}

async function pickTransferOptions(details: EndpointDetails, options: GenerationOptions): Promise<boolean> {
  const requests = (details.requestBody?.content ?? []).filter(item => item.transfer?.supported);
  const responses = [...new Map(details.responses.filter(item => /^2(?:\d{2}|xx)$/iu.test(item.statusCode))
    .flatMap(item => item.content).filter(item => item.transfer?.supported)
    .map(item => [item.contentType, item])).values()];
  const request = await pickMedia('Request Media Type', requests);
  if (request === null) { return false; }
  const response = await pickMedia('Response Media Type', responses);
  if (response === null) { return false; }
  if (request) { options.requestMediaType = request.contentType; }
  if (response) { options.responseMediaType = response.contentType; }

  if ((request ? [request] : requests).some(item => item.transfer?.kind === 'binary' ||
      item.transfer?.fields.some(part => part.kind === 'file'))) {
    const stream = await vscode.window.showQuickPick([
      { label: 'Keep upload streams open', value: 'preserve' as const },
      { label: 'Transfer upload stream ownership', value: 'transfer' as const }
    ], { title: 'API Emmet: Upload Stream Ownership' });
    if (!stream) { return false; }
    options.streamOwnership = stream.value;
  }
  if ((response ? [response] : responses).some(item => item.transfer?.kind === 'binary')) {
    const output = await vscode.window.showQuickPick([
      { label: 'Copy to a caller-owned stream', value: 'destination' as const },
      { label: 'Return a disposable download', value: 'owned' as const }
    ], { title: 'API Emmet: Download Output' });
    if (!output) { return false; }
    options.downloadStrategy = output.value;
    const metadata = await vscode.window.showQuickPick(['Include metadata', 'Omit metadata'],
      { title: 'API Emmet: Download Metadata' });
    if (!metadata) { return false; }
    options.includeDownloadMetadata = metadata === 'Include metadata';
  }
  return true;
}

async function pickMedia(title: string, media: readonly MediaDetails[]): Promise<MediaDetails | null | undefined> {
  if (media.length < 2) { return undefined; }
  const selection = await vscode.window.showQuickPick([
    { label: 'Automatic when compatible', media: undefined },
    ...media.map(item => ({ label: item.contentType, description: item.transfer?.kind, media: item }))
  ], { title: 'API Emmet: ' + title });
  return selection ? selection.media : null;
}
