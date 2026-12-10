import * as vscode from 'vscode';
import type { AuthenticationAlternative, AuthenticationStrategy, EndpointDetails, GenerationOptions } from './protocol';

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
