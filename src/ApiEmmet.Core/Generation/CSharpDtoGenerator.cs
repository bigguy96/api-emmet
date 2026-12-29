using System.Text.RegularExpressions;
using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.Core.Generation;

public sealed partial class CSharpDtoGenerator
{

    public Task<DtoResult> GenerateSchemaAsync(OpenApiSpecification specification, string schema, DtoOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var key = DtoSchemaCatalog.Find(specification, schema);
        return key is null ? Task.FromResult(Failure("schemaNotFound",
            $"Schema '{OpenApiDiagnosticRedactor.Redact(schema)}' was not found. List schemas to see available names."))
            : GenerateAsync(specification, [[new(specification.Schemas[key], DtoSchemaCatalog.Name(key), key)]],
                options, null, cancellationToken);
    }

    public Task<DtoResult> GenerateSelectedAsync(OpenApiSpecification specification, string[] schemas,
        DtoOptions? options = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (schemas is not { Length: > 0 and <= 64 } || schemas.Any(string.IsNullOrWhiteSpace))
            return Task.FromResult(Failure("invalidSelection", "Select 1 to 64 named schemas."));
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var name in schemas)
        {
            if (DtoSchemaCatalog.Find(specification, name) is not string key || !keys.Add(key))
                return Task.FromResult(Failure("invalidSelection", "Unknown or repeated schema."));
        }
        return GenerateAsync(specification, keys.Select(key => new Root[] {
            new(specification.Schemas[key], DtoSchemaCatalog.Name(key), key) }), options, null, cancellationToken);
    }

    public Task<DtoResult> GenerateAllAsync(OpenApiSpecification specification, DtoOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schemas = DtoSchemaCatalog.List(specification);
        if (schemas.Count > DtoDependencyResolver.ModelLimit)
        {
            return Task.FromResult(Failure("schemaLimit", $"Select individual schemas from specifications with over " +
                $"{DtoDependencyResolver.ModelLimit} components."));
        }

        var components = schemas.Select(schema => new Root(specification.Schemas[schema.Key], schema.Name, schema.Key));
        var componentKeys = schemas.Select(schema => schema.Key).ToHashSet(StringComparer.Ordinal);
        var api = new NamedApiSpecification("", specification);
        var operationSchemas = specification.Operations.OrderBy(operation => operation.Path, StringComparer.Ordinal)
            .ThenBy(operation => operation.Method.Method, StringComparer.Ordinal)
            .ThenBy(operation => operation.OperationId, StringComparer.Ordinal)
            .SelectMany(operation => EndpointRoots(new(api, operation), DtoEndpointScope.All, forMethod: false))
            .Where(root => root.Schema.Reference is not { } reference || !componentKeys.Contains(reference) ||
                root.Schema.ReferenceSiblings.Count > 0);
        return GenerateAsync(specification, components.Concat(operationSchemas).Select(root => (Root[])[root]),
            options, null, cancellationToken);
    }

    public Task<DtoResult> GenerateEndpointAsync(EndpointMatch endpoint, DtoEndpointScope scope = DtoEndpointScope.All,
        DtoOptions? options = null, CancellationToken cancellationToken = default) =>
        Enum.IsDefined(scope)
            ? GenerateAsync(endpoint.Api.Specification, [EndpointRoots(endpoint, scope, forMethod: false)], options, null,
                cancellationToken, endpoint)
            : Task.FromResult(Failure("invalidOptions", "Use All, Request, or Response for the endpoint scope."));

    public Task<DtoResult> GenerateMethodAsync(EndpointMatch endpoint, DtoOptions? options = null, string? template = null,
        CSharpGenerationOptions? methodOptions = null, CancellationToken cancellationToken = default)
    {
        if (template is not (null or CSharpCodeGenerator.DefaultTemplateName or "csharp-service.sbn"))
        {
            return Task.FromResult(Failure("unsupportedTemplate", "Use the bundled csharp-service template for combined method and DTO generation."));
        }

        try
        {
            return GenerateAsync(endpoint.Api.Specification,
                [EndpointRoots(endpoint, DtoEndpointScope.All, forMethod: true, methodOptions)],
                options, new(endpoint, methodOptions), cancellationToken);
        }
        catch (NotSupportedException exception)
        {
            return Task.FromResult(Failure("unsupportedMedia", OpenApiDiagnosticRedactor.Redact(exception.Message)));
        }
    }

    private static async Task<DtoResult> GenerateAsync(OpenApiSpecification specification, IEnumerable<Root[]> groups,
        DtoOptions? options, MethodRequest? method, CancellationToken token, EndpointMatch? endpoint = null)
    {
        token.ThrowIfCancellationRequested();
        options ??= new();
        var selection = method?.Options?.Selection ?? options.Selection;
        options = options with { Selection = selection };
        PackRenderer renderer;
        try
        {
            renderer = await PackRenderer.CreateAsync(selection, "dto", specification, method?.Endpoint ?? endpoint, options, token);
            if (renderer.Legacy && !options.SerializationAttributes)
                return Failure("invalidOptions", "Legacy DTOs require Newtonsoft.Json attributes for requiredness.");
        }
        catch (Exception e) when (PackRenderer.IsConfigurationError(e))
        {
            return Failure("templateLoad", e.Message);
        }

        if (options.Namespace is not { Length: <= 256 } || !NamespacePattern().IsMatch(options.Namespace) ||
            options.Namespace.Split('.').Any(CSharpProjection.IsKeyword) ||
            options.Suffix is null || !SuffixPattern().IsMatch(options.Suffix) ||
            !Enum.IsDefined(options.Naming) || !Enum.IsDefined(options.Layout) || !Enum.IsDefined(options.Collection))
        {
            return Failure("invalidOptions", "Use a valid dotted C# namespace, a suffix of up to 24 ASCII letters or digits, and supported DTO options.");
        }

        var names = DtoDependencyResolver.AllocateNames(specification, options, token);
        var declarations = new SortedDictionary<string, DtoDeclaration>(StringComparer.OrdinalIgnoreCase);
        List<DtoDiagnostic> diagnostics = [];
        string? methodCode = null;
        string? supportDeclarations = null;
        foreach (var roots in groups)
        {
            var graph = new DtoDependencyResolver(specification, options, names, token);
            try
            {
                foreach (var root in roots)
                {
                    graph.Add(root.Schema, root.Hint, root.Location);
                }

                var models = graph.Declarations();
                if (declarations.Count + models.Count(item => !declarations.ContainsKey(item.Name)) > DtoDependencyResolver.ModelLimit)
                {
                    return Failure("schemaLimit", $"Select fewer models. An output can contain up to {DtoDependencyResolver.ModelLimit} DTOs.");
                }

                foreach (var model in models)
                {
                    declarations.TryAdd(model.Name, model);
                }

                if (method is not null)
                {
                    var methodOptions = (method.Options ?? new()) with { TransferNamespace = options.Namespace, Selection = selection };
                    var generated = await new CSharpCodeGenerator().GenerateAsync(method.Endpoint, null, methodOptions,
                        graph.Mapper, token, renderer).ConfigureAwait(false);
                    if (!generated.Success)
                    {
                        return new([], generated.Diagnostics.Select(ToDiagnostic).ToArray());
                    }

                    var wrapped = await renderer.RenderAsync("Dto/client.sbn", new MethodModel(generated.Code!, generated.UsesJsonOptions, generated.UsesProvider), token)
                        .ConfigureAwait(false);
                    if (!wrapped.Success)
                    {
                        return new([], wrapped.Diagnostics.Select(ToDiagnostic).ToArray());
                    }

                    methodCode = wrapped.Code;
                    supportDeclarations = generated.SupportDeclarations;
                }
            }
            catch (DtoProjectionException exception)
            {
                diagnostics.Add(new("unsupportedSchema", exception.Message, exception.Location));
            }
        }

        var parts = new List<GeneratedDtoFile>();
        foreach (var model in declarations.Values)
        {
            if (model.Members.Count > 0 && !renderer.Supports("enum"))
                return Failure("unsupportedTemplate", "Choose a pack supporting enum generation.");
            var result = await renderer.RenderAsync(model.Members.Count == 0 ? "Dto/class.sbn" : "Dto/enum.sbn", model, token).ConfigureAwait(false);
            if (!result.Success)
            {
                return new([], [.. diagnostics, .. result.Diagnostics.Select(ToDiagnostic)]);
            }

            parts.Add(new($"{model.Name}.cs", result.Code!));
        }

        if (methodCode is not null)
        {
            parts.Insert(0, new("ApiClient.cs", methodCode));
        }
        if (supportDeclarations is not null)
        {
            parts.Add(new("ApiEmmetTransferSupport.cs", supportDeclarations));
        }

        if (parts.Count == 0 && diagnostics.Count == 0)
        {
            diagnostics.Add(new("noModels", "The selection requires no C# DTO declarations. Primitive and collection types can be used directly.", IsError: false));
        }

        if (parts.Count > 0 && options.Layout == DtoLayout.SingleFile)
        {
            parts = [new(method is null ? "ApiDtos.cs" : "ApiClient.cs",
                string.Join("\n", parts.Select(part => part.Code)))];
        }

        var files = new List<GeneratedDtoFile>();
        foreach (var part in parts)
        {
            var document = await renderer.RenderAsync("Dto/document.sbn", new DocumentModel(options.Namespace, part.Code), token)
                .ConfigureAwait(false);
            if (!document.Success)
            {
                return new([], [.. diagnostics, .. document.Diagnostics.Select(ToDiagnostic)]);
            }

            files.Add(part with { Code = document.Code! });
        }

        return new(files, diagnostics.Distinct().ToArray());
    }

    private static Root[] EndpointRoots(EndpointMatch endpoint, DtoEndpointScope scope, bool forMethod,
        CSharpGenerationOptions? options = null)
    {
        var operation = endpoint.Operation;
        var resolver = new MediaTypeResolver(endpoint.Api.Specification.Schemas);
        var basis = CSharpNames.Identifier(operation.OperationId ?? operation.Method + " " + operation.Path, "Endpoint");
        var key = $"{operation.Method.Method.ToUpperInvariant()} {operation.Path}";
        List<Root> roots = [];
        if (scope != DtoEndpointScope.Response && operation.RequestBody is { } request)
        {
            var content = forMethod ? new[] { resolver.Request(request, options?.RequestMediaType)!.Media } : request.Content;
            Add(content, basis + "Request", key + "/request", request: true);
        }

        if (scope != DtoEndpointScope.Request)
        {
            var responses = forMethod ? resolver.Responses(operation.Responses, options?.ResponseMediaType)
                : operation.Responses.Select(item => new SelectedResponse(item,
                    item.Content.Select(media => new SelectedMedia(media, ApiMediaKind.Unsupported)).ToArray())).ToArray();
            foreach (var response in responses.OrderBy(item => item.Response.StatusCode, StringComparer.Ordinal))
            {
                Add(response.Content.Select(item => item.Media), basis + "Response",
                    key + "/response/" + response.Response.StatusCode, request: false);
            }
        }

        return [.. roots];

        void Add(IEnumerable<ApiMediaType> content, string hint, string location, bool request)
        {
            foreach (var media in content.OrderBy(item => item.ContentType, StringComparer.Ordinal))
            {
                var capability = resolver.Describe(media, request);
                if (capability is { Supported: true, Kind: ApiMediaKind.Json } && media.Schema is { } schema)
                {
                    roots.Add(new(schema, hint, location + "/" + media.ContentType));
                }
                else if (capability is { Supported: true, Kind: ApiMediaKind.Multipart })
                {
                    foreach (var field in resolver.Fields(media, ApiMediaKind.Multipart).Where(item => item.Kind == "json"))
                    {
                        roots.Add(new(field.Schema, hint + CSharpNames.Identifier(field.Name, "Part"),
                            location + "/" + media.ContentType + "/" + field.Name));
                    }
                }
            }
        }
    }


    private static DtoResult Failure(string code, string message) => new([], [new(code, message)]);
    private static DtoDiagnostic ToDiagnostic(CodeGenerationDiagnostic diagnostic) =>
        new(diagnostic.Code.ToString(), OpenApiDiagnosticRedactor.Redact(diagnostic.Message), diagnostic.Template);

    private sealed record Root(ApiSchema Schema, string Hint, string Location);
    private sealed record MethodRequest(EndpointMatch Endpoint, CSharpGenerationOptions? Options);
    private sealed record MethodModel(string Code, bool UsesJson, bool UsesProvider);
    private sealed record DocumentModel(string Namespace, string Code);

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z_0-9]*(\.[A-Za-z_][A-Za-z_0-9]*)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex NamespacePattern();

    [GeneratedRegex(@"\A[A-Za-z0-9]{0,24}\z", RegexOptions.CultureInvariant)]
    private static partial Regex SuffixPattern();
}
