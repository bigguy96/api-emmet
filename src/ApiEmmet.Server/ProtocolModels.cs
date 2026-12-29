using ApiEmmet.Core.Generation;

namespace ApiEmmet.Server;

internal sealed record InitializeRequest(int? ProtocolVersion);
internal sealed record InitializeResponse(int ProtocolVersion, string ServerName, ServerCapabilities Capabilities);
internal sealed record ServerCapabilities(
    bool RemoteLoading, int MaxSpecificationBytes, int MaxMessageBytes, int HttpTimeoutSeconds, int MaxApis,
    bool DtoGeneration = true, bool AuthenticationGeneration = true, bool FileTransferGeneration = true,
    bool GenerationProfiles = true, bool TemplatePacks = true, int TemplateContextVersion = 1);

internal sealed record ApiLoadRequest(string? Alias, string? Path = null, string? Url = null);
internal sealed record ApiAliasRequest(string? Alias);
internal sealed record ApiSummary(string Alias, string Title, string Version, string SourceKind, int EndpointCount, long Revision);
internal sealed record ApiLoadResponse(ApiSummary Api, IReadOnlyList<RpcDiagnostic> Diagnostics);
internal sealed record ApiListResponse(IReadOnlyList<ApiSummary> Apis);
internal sealed record ApiUnloadResponse(string Alias);

internal sealed record EndpointListRequest(string? Alias = null, int Offset = 0, int Limit = 50);
internal sealed record EndpointSearchRequest(string? Query = null, string? Alias = null, string? Method = null, int Limit = 25);
internal sealed record EndpointInspectRequest(
    string? Method, string? OperationId = null, string? Path = null, string? Alias = null);
internal sealed record EndpointIdentity(string Alias, string Method, string Path, string? OperationId);
internal sealed record GenerationCapability(bool Supported, IReadOnlyList<RpcDiagnostic> Diagnostics);
internal sealed record EndpointSummary(
    EndpointIdentity Identity, string? Summary, IReadOnlyList<string> Tags, GenerationCapability Generation,
    bool Upload = false, bool Download = false);
internal sealed record EndpointListResponse(IReadOnlyList<EndpointSummary> Endpoints, int Total, int? NextOffset);
internal sealed record EndpointSearchResponse(IReadOnlyList<EndpointSummary> Endpoints);
internal sealed record EndpointInspectResponse(EndpointSummary Endpoint, string? Description,
    IReadOnlyList<ParameterMetadata> Parameters, RequestBodyMetadata? RequestBody,
    IReadOnlyList<ResponseMetadata> Responses, IReadOnlyList<AuthenticationAlternative> Authentication,
    IReadOnlyList<CSharpAuthenticationMode> AuthenticationStrategies,
    IReadOnlyList<DownloadStrategy> DownloadStrategies, IReadOnlyList<TransferStreamOwnership> StreamOwnerships);
internal sealed record ParameterMetadata(string Name, string Location, bool Required, string? Style, bool Explode,
    SchemaMetadata? Schema, IReadOnlyList<MediaMetadata> Content, string? Description = null);
internal sealed record RequestBodyMetadata(bool Required, IReadOnlyList<MediaMetadata> Content);
internal sealed record ResponseMetadata(string StatusCode, string? Description, IReadOnlyList<MediaMetadata> Content);
internal sealed record MediaMetadata(string ContentType, SchemaMetadata? Schema, MediaCapability? Transfer = null);
internal sealed record SchemaMetadata(string? Reference, IReadOnlyList<string> Types, string? Format,
    string? ContentEncoding = null, string? ContentMediaType = null);
internal sealed record AuthenticationAlternative(IReadOnlyList<AuthenticationRequirement> Requirements,
    int Index, bool Anonymous, bool ProviderSupported, IReadOnlyList<RpcDiagnostic> Diagnostics);
internal sealed record AuthenticationRequirement(
    string SchemeId, string? Type, string? Scheme, string? Name, string? Location, IReadOnlyList<string> Scopes,
    ApiCredentialKind Kind, string? BearerFormat);
internal sealed record SecurityListRequest(string? Alias = null, int Offset = 0, int Limit = 50);
internal sealed record SecurityCatalogEntry(string Alias, AuthenticationScheme Scheme);
internal sealed record SecurityListResponse(IReadOnlyList<SecurityCatalogEntry> Schemes, int Total, int? NextOffset,
    IReadOnlyList<CSharpAuthenticationMode> Strategies);

internal sealed record AbbreviationRequest(string? Abbreviation, string? Alias = null, string? Template = null,
    bool IncludeDtos = false, DtoOptions? DtoOptions = null, CSharpGenerationOptions? GenerationOptions = null);
internal sealed record AbbreviationSuggestRequest(
    string? Query = null, string? Alias = null, string? Method = null, string? Template = null, int Limit = 25);
internal sealed record AbbreviationValidationResponse(bool Valid, EndpointSummary? Endpoint, string? Template,
    IReadOnlyList<RpcDiagnostic> Diagnostics, IReadOnlyList<EndpointIdentity> Candidates);
internal sealed record AbbreviationSuggestion(string Abbreviation, EndpointSummary Endpoint);
internal sealed record AbbreviationSuggestResponse(IReadOnlyList<AbbreviationSuggestion> Suggestions);
internal sealed record AbbreviationExpandResponse(
    string Code, string Template, EndpointIdentity? Endpoint, IReadOnlyList<RpcDiagnostic> Diagnostics,
    IReadOnlyList<GeneratedDtoFile>? Files = null, IReadOnlyList<GeneratedDtoFile>? SupportFiles = null);
internal sealed record SchemaListRequest(string? Alias = null, string? Query = null, int Offset = 0, int Limit = 50);
internal sealed record SchemaEntry(string Alias, string Name, string Key, string? Description, IReadOnlyList<string> Types,
    int PropertyCount, bool IsEnum);
internal sealed record SchemaListResponse(IReadOnlyList<SchemaEntry> Schemas, int Total, int? NextOffset);
internal sealed record SchemaRequest(string? Alias, string? Schema, DtoOptions? Options = null);
internal sealed record SelectedSchemasRequest(string? Alias, string[] Schemas, DtoOptions? Options = null);
internal sealed record SchemaAllRequest(string? Alias, DtoOptions? Options = null);
internal sealed record SchemaDependenciesRequest(string? Abbreviation, string? Alias = null,
    DtoEndpointScope Scope = DtoEndpointScope.All, DtoOptions? Options = null, bool IncludeMethod = false,
    CSharpGenerationOptions? GenerationOptions = null);
internal sealed record SchemaInspection(SchemaEntry Schema, IReadOnlyList<SchemaProperty> Properties,
    bool HasAllOf, bool HasPolymorphism, string? Reference, bool AdditionalPropertiesAllowed);
internal sealed record SchemaProperty(string Name, bool Required, SchemaMetadata Schema);
internal sealed record SchemaGenerationResponse(IReadOnlyList<GeneratedDtoFile> Files, IReadOnlyList<RpcDiagnostic> Diagnostics);
internal sealed record TemplateListResponse(IReadOnlyList<string> Templates, string DefaultTemplate);
internal sealed record ShutdownResponse(bool ShuttingDown);

internal sealed record RpcDiagnostic(string Code, string Severity, string Message, string? Pointer = null);
internal sealed record RpcErrorData(
    string Code, IReadOnlyList<RpcDiagnostic> Diagnostics, IReadOnlyList<EndpointIdentity>? Candidates = null);
