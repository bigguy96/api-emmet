using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.Generation;
using StreamJsonRpc;

namespace ApiEmmet.Server;

internal sealed partial class ServerRpc(ServerOptions options, SpecificationLoader loader, CSharpCodeGenerator generator)
{
    private const int ProtocolVersion = 1;
    private const int MaximumPageSize = 200;
    private readonly ApiCatalog _catalog = new(options, loader);
    private readonly AbbreviationParser _abbreviations = new();
    private int _state;

    [JsonRpcMethod("initialize", UseSingleObjectParameterDeserialization = true)]
    public InitializeResponse Initialize(InitializeRequest? request)
    {
        if (request?.ProtocolVersion is not { } version)
        {
            throw RpcErrors.Invalid("Supply protocolVersion.");
        }

        if (version != ProtocolVersion)
        {
            throw RpcErrors.Failure("protocolVersionUnsupported", $"This server supports protocol version {ProtocolVersion}.");
        }

        if (Interlocked.CompareExchange(ref _state, 1, 0) == 2)
        {
            throw RpcErrors.Failure("shuttingDown", "The server is shutting down.");
        }

        return new(ProtocolVersion, "ApiEmmet.Server",
            new(options.AllowRemote, options.MaxSpecificationBytes, options.MaxMessageBytes, options.HttpTimeoutSeconds,
                options.MaxApis));
    }

    [JsonRpcMethod("api/load", UseSingleObjectParameterDeserialization = true)]
    public Task<ApiLoadResponse> Load(ApiLoadRequest? request, CancellationToken token)
    {
        RequireReady(token);
        var alias = RequireAlias(request?.Alias);
        return _catalog.LoadAsync(alias, loader.GetSource(request!), token);
    }

    [JsonRpcMethod("api/list")]
    public ApiListResponse ListApis(CancellationToken token)
    {
        RequireReady(token);
        return new(_catalog.Snapshot.Apis.Select(api => api.Summary).ToArray());
    }

    [JsonRpcMethod("api/reload", UseSingleObjectParameterDeserialization = true)]
    public Task<ApiLoadResponse> Reload(ApiAliasRequest? request, CancellationToken token)
    {
        RequireReady(token);
        return _catalog.ReloadAsync(RequireAlias(request?.Alias), token);
    }

    [JsonRpcMethod("api/unload", UseSingleObjectParameterDeserialization = true)]
    public Task<ApiUnloadResponse> Unload(ApiAliasRequest? request, CancellationToken token)
    {
        RequireReady(token);
        return _catalog.UnloadAsync(RequireAlias(request?.Alias), token);
    }

    [JsonRpcMethod("endpoint/list", UseSingleObjectParameterDeserialization = true)]
    public EndpointListResponse ListEndpoints(EndpointListRequest? request, CancellationToken token)
    {
        RequireReady(token);
        request ??= new();
        ValidateLimit(request.Limit);
        if (request.Offset < 0)
        {
            throw RpcErrors.Invalid("offset must be nonnegative.");
        }

        var apis = _catalog.Snapshot.Select(OptionalAlias(request.Alias)).ToArray();
        var entries = apis.SelectMany(api => api.Document.Specification.Operations
            .OrderBy(operation => operation.Path, StringComparer.Ordinal)
            .ThenBy(operation => operation.Method.Method, StringComparer.Ordinal)
            .Select(operation => new EndpointMatch(api.Document, operation)));
        var total = apis.Sum(api => api.Document.Specification.Operations.Count);
        var page = entries.Skip(request.Offset).Take(request.Limit)
            .Select(endpoint => ProtocolMetadata.Summarize(endpoint, generator, token)).ToArray();
        var next = request.Offset < total - page.Length ? request.Offset + page.Length : (int?)null;
        return new(page, total, next);
    }

    [JsonRpcMethod("endpoint/search", UseSingleObjectParameterDeserialization = true)]
    public EndpointSearchResponse SearchEndpoints(EndpointSearchRequest? request, CancellationToken token)
    {
        RequireReady(token);
        request ??= new();
        var matches = Search(_catalog.Snapshot, request.Query, request.Alias, request.Method, request.Limit);
        return new(matches.Select(match => ProtocolMetadata.Summarize(match.Endpoint, generator, token)).ToArray());
    }

    [JsonRpcMethod("endpoint/inspect", UseSingleObjectParameterDeserialization = true)]
    public EndpointInspectResponse InspectEndpoint(EndpointInspectRequest? request, CancellationToken token)
    {
        RequireReady(token);
        if (request is null || (request.OperationId is null) == (request.Path is null) ||
            string.IsNullOrWhiteSpace(request.OperationId ?? request.Path) ||
            request.Path is { } path && !path.StartsWith('/'))
        {
            throw RpcErrors.Invalid("Supply exactly one operationId or an OpenAPI path beginning with '/'.");
        }

        var method = ParseMethod(request.Method) ?? throw RpcErrors.Invalid("Supply an HTTP method.");
        EndpointSelector selector = request.Path is { } route
            ? new EndpointSelector.Route(route)
            : new EndpointSelector.OperationId(request.OperationId!);
        var resolution = _catalog.Snapshot.Resolver.Resolve(new(method, selector, OptionalAlias(request.Alias)));
        if (resolution.Match is not { } match)
        {
            throw RpcErrors.Failure("endpointResolutionFailed", "The endpoint could not be resolved.",
                [ResolutionDiagnostic(resolution.Error!)], resolution.Candidates.Select(ProtocolMetadata.Identity).ToArray());
        }

        return ProtocolMetadata.Inspect(match, generator, token);
    }

    [JsonRpcMethod("abbreviation/validate", UseSingleObjectParameterDeserialization = true)]
    public AbbreviationValidationResponse ValidateAbbreviation(AbbreviationRequest? request, CancellationToken token)
    {
        RequireReady(token);
        if (DtoAbbreviation.TryParseSchema(request?.Abbreviation ?? "", out var alias, out var schema))
        {
            var document = FindAbbreviationApi(request!, alias);
            var valid = DtoSchemaCatalog.Find(document.Specification, schema) is not null;
            return new(valid, null, null, valid ? [] : [new("schemaNotFound", "error", "The schema is not in the loaded API.")], []);
        }

        var (match, template, diagnostics, candidates) = ResolveAbbreviation(request);
        return new(match is not null, match is null ? null : ProtocolMetadata.Summarize(match, generator, token, request?.GenerationOptions),
            template, diagnostics, candidates);
    }

    [JsonRpcMethod("security/list", UseSingleObjectParameterDeserialization = true)]
    public SecurityListResponse ListSecurity(SecurityListRequest? request, CancellationToken token)
    {
        RequireReady(token);
        request ??= new();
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

        var catalog = snapshot.Select(alias).SelectMany(api =>
        {
            token.ThrowIfCancellationRequested();
            return AuthenticationResolver.Schemes(api.Document.Specification)
                .Select(scheme => new SecurityCatalogEntry(api.Document.Name, scheme));
        }).ToArray();
        var page = catalog.Skip(request.Offset).Take(request.Limit).ToArray();
        var next = request.Offset < catalog.Length - page.Length ? request.Offset + page.Length : (int?)null;
        return new(page, catalog.Length, next, AuthenticationResolver.Strategies);
    }

    [JsonRpcMethod("abbreviation/suggest", UseSingleObjectParameterDeserialization = true)]
    public AbbreviationSuggestResponse SuggestAbbreviations(AbbreviationSuggestRequest? request, CancellationToken token)
    {
        RequireReady(token);
        request ??= new();
        var template = request.Template ?? CSharpCodeGenerator.DefaultTemplateName;
        if (!IsSelectableTemplate(template))
        {
            throw RpcErrors.Invalid("Select a template returned by template/list.");
        }

        var snapshot = _catalog.Snapshot;
        List<AbbreviationSuggestion> suggestions = [];
        foreach (var suggestion in Search(snapshot, request.Query, request.Alias, request.Method, request.Limit))
        {
            token.ThrowIfCancellationRequested();
            var endpoint = suggestion.Endpoint;
            var text = $"api:{endpoint.Api.Name}:{endpoint.Operation.Method}:{suggestion.Selector.Value}:{template}";
            if (_abbreviations.Parse(text).Request is { } parsed && snapshot.Resolver.Resolve(parsed).Match == endpoint)
            {
                suggestions.Add(new(text, ProtocolMetadata.Summarize(endpoint, generator, token)));
            }
        }

        return new(suggestions);
    }

    [JsonRpcMethod("abbreviation/expand", UseSingleObjectParameterDeserialization = true)]
    public async Task<AbbreviationExpandResponse> ExpandAbbreviation(AbbreviationRequest? request, CancellationToken token)
    {
        RequireReady(token);
        if (DtoAbbreviation.TryParseSchema(request?.Abbreviation ?? "", out var alias, out var schema))
        {
            var document = FindAbbreviationApi(request!, alias);
            var dto = DtoResponse(await _dto.GenerateSchemaAsync(document.Specification, schema, request!.DtoOptions, token)
                .ConfigureAwait(false));
            return new(dto.Files.FirstOrDefault()?.Code ?? "", "csharp-dto", null, dto.Diagnostics, dto.Files);
        }

        var (match, template, diagnostics, candidates) = ResolveAbbreviation(request);
        if (match is null)
        {
            throw RpcErrors.Failure("invalidAbbreviation", "The abbreviation could not be expanded.", diagnostics, candidates);
        }

        DtoAbbreviation.MethodOnly(request?.Abbreviation ?? "", out var includeDtos);
        if (includeDtos || request?.IncludeDtos == true)
        {
            var dto = DtoResponse(await _dto.GenerateMethodAsync(match, request?.DtoOptions, template,
                request?.GenerationOptions, token).ConfigureAwait(false));
            return new(dto.Files.FirstOrDefault()?.Code ?? "", template!, ProtocolMetadata.Identity(match), dto.Diagnostics, dto.Files);
        }

        var result = await generator.GenerateAsync(match, template, request?.GenerationOptions, token).ConfigureAwait(false);
        var generationDiagnostics = result.Diagnostics.Select(ProtocolMetadata.Diagnostic).ToArray();
        if (result.Code is not { } code)
        {
            throw RpcErrors.Failure("generationFailed", "C# generation failed.", generationDiagnostics);
        }

        return new(code, template!, ProtocolMetadata.Identity(match), generationDiagnostics,
            SupportFiles: result.SupportFile is { } file ? [file] : null);
    }

    [JsonRpcMethod("template/list")]
    public TemplateListResponse ListTemplates(CancellationToken token)
    {
        RequireReady(token);
        return new(ReadTemplates(), CSharpCodeGenerator.DefaultTemplateName);
    }

    [JsonRpcMethod("shutdown")]
    public ShutdownResponse Shutdown()
    {
        Interlocked.Exchange(ref _state, 2);
        return new(true);
    }

    private (EndpointMatch? Match, string? Template, RpcDiagnostic[] Diagnostics, EndpointIdentity[] Candidates)
        ResolveAbbreviation(AbbreviationRequest? input)
    {
        var text = DtoAbbreviation.MethodOnly(input?.Abbreviation ?? "", out var combined);
        var parsed = _abbreviations.Parse(text);
        if (parsed.Request is not { } request)
        {
            var error = parsed.Error!;
            // The unsupported method diagnostic from Core quotes the user-supplied method token.
            var message = error.Code == AbbreviationErrorCode.UnsupportedMethod
                ? "The abbreviation contains an unsupported HTTP method."
                : error.Message;
            return (null, null, [new(ProtocolMetadata.Name(error.Code), "error", message)], []);
        }

        var alias = OptionalAlias(input?.Alias);
        if (alias is not null && request.ApiName is { } named &&
            !alias.Equals(named, StringComparison.OrdinalIgnoreCase))
        {
            return (null, null, [new("aliasMismatch", "error", "The abbreviation and alias name different APIs.")], []);
        }

        var template = input?.Template ?? request.Template ?? CSharpCodeGenerator.DefaultTemplateName;
        if ((combined || input?.IncludeDtos == true) && template != CSharpCodeGenerator.DefaultTemplateName)
        {
            return (null, null, [new("unsupportedTemplate", "error", "Select csharp-service for combined method and DTO generation.")], []);
        }

        if (!IsSelectableTemplate(template))
        {
            return (null, null, [new("invalidTemplateName", "error", "Select a template returned by template/list.")], []);
        }

        var resolved = _catalog.Snapshot.Resolver.Resolve(request with { ApiName = request.ApiName ?? alias });
        return resolved.Match is { } match ? (match, template, [], [])
            : (null, template, [ResolutionDiagnostic(resolved.Error!)],
                resolved.Candidates.Select(ProtocolMetadata.Identity).ToArray());
    }

    private IReadOnlyList<EndpointSuggestion> Search(
        CatalogSnapshot snapshot, string? query, string? alias, string? method, int limit)
    {
        ValidateLimit(limit);
        alias = OptionalAlias(alias);
        if (alias is not null && snapshot.Find(alias) is null)
        {
            throw RpcErrors.Failure("apiNotFound", "That API alias is not loaded.");
        }

        return snapshot.Resolver.Suggest(query, ParseMethod(method), alias, limit);
    }

    private HttpMethod? ParseMethod(string? method) => method is null ? null
        : _abbreviations.TryParseMethod(method, out var parsed) ? parsed
        : throw RpcErrors.Invalid("Supply a supported HTTP method.");

    private static string RequireAlias(string? alias) => EndpointResolver.IsValidAlias(alias)
        ? alias! : throw RpcErrors.Invalid("An alias is required and cannot contain colons, whitespace, or control characters.");

    private static string? OptionalAlias(string? alias) => alias is null ? null : RequireAlias(alias);

    private static void ValidateLimit(int limit)
    {
        if (limit is < 1 or > MaximumPageSize)
        {
            throw RpcErrors.Invalid($"limit must be between 1 and {MaximumPageSize}.");
        }
    }

    private bool IsSelectableTemplate(string template) => ReadTemplates().Contains(template, StringComparer.Ordinal);

    private IReadOnlyList<string> ReadTemplates()
    {
        try
        {
            return generator.GetAvailableTemplates();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw RpcErrors.Failure("templatesUnavailable", "The bundled template directory could not be read.");
        }
    }

    private static RpcDiagnostic ResolutionDiagnostic(EndpointResolutionError error) =>
        new(ProtocolMetadata.Name(error.Code), "error", error.Code switch
        {
            EndpointResolutionErrorCode.ApiNotFound => "That API alias is not loaded.",
            EndpointResolutionErrorCode.AmbiguousEndpoint => "More than one operation matches. Select an API alias or exact route.",
            _ => "No operation matches the method and selector."
        });

    private void RequireReady(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        switch (Volatile.Read(ref _state))
        {
            case 0:
                throw RpcErrors.Failure("notInitialized", "Call initialize before using this method.");
            case 2:
                throw RpcErrors.Failure("shuttingDown", "The server is shutting down.");
        }
    }
}
