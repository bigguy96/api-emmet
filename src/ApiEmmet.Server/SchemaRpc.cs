using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.Generation;
using ApiEmmet.Core.OpenApi;
using StreamJsonRpc;

namespace ApiEmmet.Server;

internal sealed partial class ServerRpc
{
    private readonly CSharpDtoGenerator _dto = new();

    [JsonRpcMethod("schema/list", UseSingleObjectParameterDeserialization = true)]
    public SchemaListResponse ListSchemas(SchemaListRequest? request, CancellationToken token) =>
        FindSchemas(request ?? new(), token);

    [JsonRpcMethod("schema/search", UseSingleObjectParameterDeserialization = true)]
    public SchemaListResponse SearchSchemas(SchemaListRequest? request, CancellationToken token) =>
        FindSchemas(request ?? new(Limit: 25), token);

    [JsonRpcMethod("schema/inspect", UseSingleObjectParameterDeserialization = true)]
    public SchemaInspection InspectSchema(SchemaRequest? request, CancellationToken token)
    {
        RequireReady(token);
        var api = RequiredApi(request?.Alias);
        var name = RequiredSchema(request?.Schema);
        var key = DtoSchemaCatalog.Find(api.Specification, name);
        var summary = DtoSchemaCatalog.List(api.Specification).FirstOrDefault(item => item.Key == key) ??
            throw RpcErrors.Failure("schemaNotFound", "The schema is not in the loaded API.");
        var schema = api.Specification.Schemas[summary.Key];
        return new(Entry(api.Name, summary), schema.Properties.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new SchemaProperty(pair.Key, schema.RequiredProperties.Contains(pair.Key, StringComparer.Ordinal),
                new(pair.Value.Reference, TypeNames(pair.Value.Types), pair.Value.Format))).ToArray(),
            schema.AllOf.Count > 0, schema.HasDiscriminator || schema.OneOf.Count > 0 || schema.AnyOf.Count > 0,
            schema.Reference, schema.AdditionalPropertiesAllowed);
    }

    [JsonRpcMethod("schema/generate", UseSingleObjectParameterDeserialization = true)]
    public async Task<SchemaGenerationResponse> GenerateSchema(SchemaRequest? request, CancellationToken token)
    {
        RequireReady(token);
        var api = RequiredApi(request?.Alias);
        return DtoResponse(await _dto.GenerateSchemaAsync(api.Specification, RequiredSchema(request?.Schema),
            request?.Options, token).ConfigureAwait(false));
    }

    [JsonRpcMethod("schema/generateSelected", UseSingleObjectParameterDeserialization = true)]
    public async Task<SchemaGenerationResponse> GenerateSelectedSchemas(SelectedSchemasRequest request, CancellationToken token)
    {
        RequireReady(token);
        if (request?.Schemas is not { Length: > 0 and <= 64 }) throw RpcErrors.Invalid("Select 1 to 64 schemas.");
        return DtoResponse(await _dto.GenerateSelectedAsync(RequiredApi(request.Alias).Specification,
            request.Schemas, request.Options, token).ConfigureAwait(false));
    }

    [JsonRpcMethod("schema/generateAll", UseSingleObjectParameterDeserialization = true)]
    public async Task<SchemaGenerationResponse> GenerateAllSchemas(SchemaAllRequest? request, CancellationToken token)
    {
        RequireReady(token);
        return DtoResponse(await _dto.GenerateAllAsync(RequiredApi(request?.Alias).Specification, request?.Options, token)
            .ConfigureAwait(false));
    }

    [JsonRpcMethod("schema/generateDependencies", UseSingleObjectParameterDeserialization = true)]
    public async Task<SchemaGenerationResponse> GenerateSchemaDependencies(SchemaDependenciesRequest? request, CancellationToken token)
    {
        RequireReady(token);
        if (request is null)
        {
            throw RpcErrors.Invalid("Supply an endpoint abbreviation.");
        }

        var (match, template, diagnostics, candidates) = ResolveAbbreviation(
            new(request.Abbreviation, request.Alias, IncludeDtos: request.IncludeMethod));
        if (match is null)
        {
            throw RpcErrors.Failure("endpointResolutionFailed", "The endpoint could not be resolved.", diagnostics, candidates);
        }

        return DtoResponse(request.IncludeMethod
            ? await _dto.GenerateMethodAsync(match, request.Options, template, request.GenerationOptions, token).ConfigureAwait(false)
            : await _dto.GenerateEndpointAsync(match, request.Scope, request.Options, token).ConfigureAwait(false));
    }

    private SchemaListResponse FindSchemas(SchemaListRequest request, CancellationToken token)
    {
        RequireReady(token);
        ValidateLimit(request.Limit);
        if (request.Offset < 0)
        {
            throw RpcErrors.Invalid("offset must be nonnegative.");
        }

        var snapshot = _catalog.Snapshot;
        var alias = OptionalAlias(request.Alias);
        if (alias is not null && snapshot.Find(alias) is null)
        {
            throw RpcErrors.Failure("apiNotFound", "That API alias is not loaded.");
        }

        var schemas = snapshot.Select(alias).SelectMany(api =>
        {
            token.ThrowIfCancellationRequested();
            return DtoSchemaCatalog.List(api.Document.Specification, request.Query)
                .Select(schema => Entry(api.Document.Name, schema));
        }).ToArray();
        var page = schemas.Skip(request.Offset).Take(request.Limit).ToArray();
        return new(page, schemas.Length,
            request.Offset < schemas.Length - page.Length ? request.Offset + page.Length : null);
    }

    private NamedApiSpecification RequiredApi(string? alias) =>
        _catalog.Snapshot.Find(RequireAlias(alias))?.Document ??
        throw RpcErrors.Failure("apiNotFound", "That API alias is not loaded.");

    private NamedApiSpecification FindAbbreviationApi(AbbreviationRequest request, string alias)
    {
        if (OptionalAlias(request.Alias) is { } supplied && !supplied.Equals(alias, StringComparison.OrdinalIgnoreCase))
        {
            throw RpcErrors.Invalid("The abbreviation and alias name different APIs.");
        }

        return RequiredApi(alias);
    }

    private static SchemaEntry Entry(string alias, SchemaSummary schema) =>
        new(alias, schema.Name, schema.Key, schema.Description, TypeNames(schema.Types), schema.PropertyCount, schema.IsEnum);

    private static string[] TypeNames(IReadOnlyList<ApiSchemaType> types) =>
        types.Select(type => type.ToString().ToLowerInvariant()).ToArray();

    private static string RequiredSchema(string? value) => string.IsNullOrEmpty(value)
        ? throw RpcErrors.Invalid("Supply a schema name or JSON Pointer.") : value;

    private static SchemaGenerationResponse DtoResponse(DtoResult result) =>
        new(result.Files, result.Diagnostics.Select(item =>
            new RpcDiagnostic(item.Code, item.IsError ? "error" : "info", item.Message, item.Location)).ToArray());
}
