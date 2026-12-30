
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
  upload?: boolean;
  download?: boolean;
}

export interface MediaDetails {
  contentType: string;
  transfer?: { kind: string; supported: boolean; diagnostic?: string;
    fields: { name: string; kind: string; required: boolean; multiple: boolean; contentType?: string }[] };
}

export interface EndpointDetails {
  endpoint: Endpoint;
  description?: string;
  parameters: { name: string; location: string; required: boolean }[];
  requestBody?: { required: boolean; content: MediaDetails[] };
  responses: { statusCode: string; description?: string; content: MediaDetails[] }[];
  authentication: AuthenticationAlternative[];
  authenticationStrategies?: AuthenticationStrategy[];
  downloadStrategies?: ('destination' | 'owned')[];
  streamOwnerships?: ('preserve' | 'transfer')[];
}

export type AuthenticationStrategy = 'requestCallback' | 'httpClientHandler' | 'credentialProvider';
export interface AuthenticationAlternative {
  requirements: { schemeId: string; type?: string; kind?: string; scopes: string[] }[];
  index?: number;
  anonymous?: boolean;
  providerSupported?: boolean;
  diagnostics?: Diagnostic[];
}

export interface Selection {
  profile?: string;
  pack?: string;
  directories?: string[];
  serializer?: string;
  options?: Record<string, string>;
}
interface Profile { id: string; displayName: string; dependencies: string[]; references: string[] }
interface Pack { manifest: Profile & { profiles: string[]; description: string }; directory: string }
type Catalog = Method<{ directories: string[] }, { packs: Pack[]; diagnostics: string[] }>;

export interface GenerationOptions {
  selection?: Selection;
  authentication?: AuthenticationStrategy;
  authenticationAlternative?: number;
  credentialProviderName?: string;
  includeOptionalHeaders?: boolean;
  requestMediaType?: string;
  responseMediaType?: string;
  downloadStrategy?: 'destination' | 'owned';
  streamOwnership?: 'preserve' | 'transfer';
  includeDownloadMetadata?: boolean;
}

export interface Suggestion {
  abbreviation: string;
  endpoint: Endpoint;
}

export interface Expansion {
  code: string;
  template: string;
  endpoint?: EndpointIdentity;
  diagnostics: Diagnostic[];
  files?: GeneratedFile[];
  supportFiles?: GeneratedFile[];
}

export interface Schema {
  alias: string;
  name: string;
  key: string;
  description?: string;
  types: string[];
  propertyCount: number;
  isEnum: boolean;
}

export interface DtoOptions {
  selection?: Selection;
  namespace?: string;
  layout?: 'singleFile' | 'multipleFiles';
  collection?: 'array' | 'list';
  naming?: 'pascalCase' | 'preserve';
  suffix?: string;
  xmlDocumentation?: boolean;
  serializationAttributes?: boolean;
}

export interface GeneratedFile { fileName: string; code: string }
export interface DtoResult { files: GeneratedFile[]; diagnostics: Diagnostic[] }
type SchemaFilter = { alias?: string; query?: string; limit?: number; offset?: number };
type SchemaPage = { schemas: Schema[]; total: number; nextOffset?: number };
type SchemaInput = { alias: string; schema: string };

export interface TemplateList {
  templates: string[];
  defaultTemplate: string;
}

type Method<P, R> = { params: P; result: R };
type Filter = { alias?: string; query?: string; method?: string; limit?: number };
type AbbreviationInput = {
  abbreviation: string; template?: string; includeDtos?: boolean; dtoOptions?: DtoOptions; generationOptions?: GenerationOptions;
};
type ApiResult = { api: ApiSummary; diagnostics: Diagnostic[] };

export interface Protocol {
  initialize: Method<{ protocolVersion: number }, {
    protocolVersion: number;
    capabilities: { remoteLoading: boolean; maxMessageBytes?: number; generationProfiles?: boolean; dtoGeneration?: boolean; authenticationGeneration?: boolean; fileTransferGeneration?: boolean; templatePacks?: boolean; templateContextVersion?: number };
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
  'security/list': Method<{ alias?: string; offset?: number; limit?: number }, {
    schemes: { alias: string; scheme: { id: string; kind: string; providerDiagnostic?: string;
      flows: { kind: string; scopes: string[]; tokenUrl?: string; authorizationUrl?: string }[] } }[];
    total: number; nextOffset?: number; strategies: AuthenticationStrategy[];
  }>;
  'abbreviation/validate': Method<AbbreviationInput, { valid: boolean; diagnostics: Diagnostic[] }>;
  'abbreviation/suggest': Method<Filter & { template?: string }, { suggestions: Suggestion[] }>;
  'abbreviation/expand': Method<AbbreviationInput, Expansion>;
  'schema/list': Method<SchemaFilter, SchemaPage>;
  'schema/search': Method<SchemaFilter, SchemaPage>;
  'schema/inspect': Method<SchemaInput, { schema: Schema; properties: { name: string; required: boolean }[] }>;
  'schema/generate': Method<SchemaInput & { options?: DtoOptions }, DtoResult>;
  'schema/generateAll': Method<{ alias: string; options?: DtoOptions }, DtoResult>;
  'schema/generateSelected': Method<{ alias: string; schemas: string[]; options?: DtoOptions }, DtoResult>;
  'schema/generateDependencies': Method<{
    abbreviation: string; scope?: 'all' | 'request' | 'response'; options?: DtoOptions; includeMethod?: boolean;
    generationOptions?: GenerationOptions;
  }, DtoResult>;
  'profile/list': Method<undefined, Profile[]>;
  'profile/detect': Method<{ projects: string[] }, { suggested?: string; diagnostics: string[]; candidates: string[] }>;
  'template/packs': Catalog;
  'template/reload': Catalog;
  'template/validate': Catalog;
  'template/scaffold': Method<{ id: string; profile?: string; displayName?: string; mode?: string }, Record<string, string>>;
  'template/preview': Method<AbbreviationInput, Expansion>;
  'template/list': Method<undefined, TemplateList>;
  shutdown: Method<undefined, { shuttingDown: boolean }>;
}

export type Call = <M extends keyof Protocol>(
  method: M, params: Protocol[M]['params'], signal?: AbortSignal
) => Promise<Protocol[M]['result']>;
