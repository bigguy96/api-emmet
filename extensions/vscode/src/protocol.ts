
export interface Diagnostic {
  code: string;
  severity: string;
  message: string;
  pointer?: string;
}

export interface ApiSummary {
  alias: string;
  title: string;
  sourceKind: 'file' | 'url';
  endpointCount: number;
  revision: number;
}

export interface EndpointIdentity {
  alias: string;
  method: string;
  path: string;
  operationId?: string;
}

export interface Endpoint {
  identity: EndpointIdentity;
  summary?: string;
  tags: string[];
  generation: { supported: boolean; diagnostics: Diagnostic[] };
}

export interface EndpointDetails {
  endpoint: Endpoint;
  description?: string;
  parameters: { name: string; location: string; required: boolean }[];
  requestBody?: { required: boolean; content: { contentType: string }[] };
  responses: { statusCode: string; description?: string; content: { contentType: string }[] }[];
  authentication: { requirements: { schemeId: string; type?: string; scopes: string[] }[] }[];
}

export interface Suggestion {
  abbreviation: string;
  endpoint: Endpoint;
}

export interface Expansion {
  code: string;
  template: string;
  endpoint: EndpointIdentity;
  diagnostics: Diagnostic[];
}

export interface TemplateList {
  templates: string[];
  defaultTemplate: string;
}

type Method<P, R> = { params: P; result: R };
type Filter = { alias?: string; query?: string; method?: string; limit?: number };
type AbbreviationInput = { abbreviation: string; template?: string };
type ApiResult = { api: ApiSummary; diagnostics: Diagnostic[] };

export interface Protocol {
  initialize: Method<{ protocolVersion: number }, {
    protocolVersion: number;
    capabilities: { remoteLoading: boolean };
  }>;
  'api/load': Method<{ alias: string; path?: string; url?: string }, ApiResult>;
  'api/list': Method<undefined, { apis: ApiSummary[] }>;
  'api/reload': Method<{ alias: string }, ApiResult>;
  'api/unload': Method<{ alias: string }, { alias: string }>;
  'endpoint/list': Method<{ alias?: string; offset?: number; limit?: number }, {
    endpoints: Endpoint[]; total: number; nextOffset?: number;
  }>;
  'endpoint/search': Method<Filter, { endpoints: Endpoint[] }>;
  'endpoint/inspect': Method<{ alias?: string; method: string; path?: string; operationId?: string }, EndpointDetails>;
  'abbreviation/validate': Method<AbbreviationInput, { valid: boolean; diagnostics: Diagnostic[] }>;
  'abbreviation/suggest': Method<Filter & { template?: string }, { suggestions: Suggestion[] }>;
  'abbreviation/expand': Method<AbbreviationInput, Expansion>;
  'template/list': Method<undefined, TemplateList>;
  shutdown: Method<undefined, { shuttingDown: boolean }>;
}

export type Call = <M extends keyof Protocol>(
  method: M, params: Protocol[M]['params'], signal?: AbortSignal
) => Promise<Protocol[M]['result']>;
