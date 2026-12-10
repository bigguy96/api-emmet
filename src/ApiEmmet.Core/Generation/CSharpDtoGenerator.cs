using System.Text.RegularExpressions;
using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.Core.Generation;

public sealed partial class CSharpDtoGenerator
{
    private static readonly string Templates = Path.Combine(CSharpCodeGenerator.BundledDirectory, "Dto");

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
                cancellationToken)
            : Task.FromResult(Failure("invalidOptions", "Use All, Request, or Response for the endpoint scope."));

    public Task<DtoResult> GenerateMethodAsync(EndpointMatch endpoint, DtoOptions? options = null, string? template = null,
        CSharpGenerationOptions? methodOptions = null, CancellationToken cancellationToken = default)
    {
        if (template is not (null or CSharpCodeGenerator.DefaultTemplateName or "csharp-service.sbn"))
        {
            return Task.FromResult(Failure("unsupportedTemplate", "Use the bundled csharp-service template for combined method and DTO generation."));
        }

        return GenerateAsync(endpoint.Api.Specification, [EndpointRoots(endpoint, DtoEndpointScope.All, forMethod: true)],
            options, new(endpoint, methodOptions), cancellationToken);
    }

    private static async Task<DtoResult> GenerateAsync(OpenApiSpecification specification, IEnumerable<Root[]> groups,
        DtoOptions? options, MethodRequest? method, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        options ??= new();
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
                    var generated = await new CSharpCodeGenerator().GenerateAsync(method.Endpoint, null, method.Options,
                        graph.Mapper, token).ConfigureAwait(false);
                    if (!generated.Success)
                    {
                        return new([], generated.Diagnostics.Select(ToDiagnostic).ToArray());
                    }

                    var operation = method.Endpoint.Operation;
                    var usesJson = operation.RequestBody is not null || operation.Responses.Any(response =>
                        UsesMethodResponse(response) && response.Content.Count > 0);
                    var wrapped = await RenderAsync("client.sbn", new MethodModel(generated.Code!, usesJson), token)
                        .ConfigureAwait(false);
                    if (!wrapped.Success)
                    {
                        return new([], wrapped.Diagnostics.Select(ToDiagnostic).ToArray());
                    }

                    methodCode = wrapped.Code;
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
            var result = await RenderAsync(model.Members.Count == 0 ? "class.sbn" : "enum.sbn", model, token).ConfigureAwait(false);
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
            var document = await RenderAsync("document.sbn", new DocumentModel(options.Namespace, part.Code), token)
                .ConfigureAwait(false);
            if (!document.Success)
            {
                return new([], [.. diagnostics, .. document.Diagnostics.Select(ToDiagnostic)]);
            }

            files.Add(part with { Code = document.Code! });
        }

        return new(files, diagnostics.Distinct().ToArray());
    }

    private static Root[] EndpointRoots(EndpointMatch endpoint, DtoEndpointScope scope, bool forMethod)
    {
        var operation = endpoint.Operation;
        var basis = CSharpNames.Identifier(operation.OperationId ?? operation.Method + " " + operation.Path, "Endpoint");
        var key = $"{operation.Method.Method.ToUpperInvariant()} {operation.Path}";
        List<Root> roots = [];
        if (scope != DtoEndpointScope.Response && operation.RequestBody is { } request)
        {
            Add(request.Content, basis + "Request", key + "/request");
        }

        if (scope != DtoEndpointScope.Request)
        {
            foreach (var response in operation.Responses.OrderBy(item => item.StatusCode, StringComparer.Ordinal))
            {
                if (!forMethod || UsesMethodResponse(response))
                {
                    Add(response.Content, basis + "Response", key + "/response/" + response.StatusCode);
                }
            }
        }

        return [.. roots];

        void Add(IReadOnlyList<ApiMediaType> content, string hint, string location)
        {
            var selected = forMethod ? new[] { CSharpProjection.JsonContent(content) }.OfType<ApiMediaType>() :
                content.OrderBy(item => item.ContentType, StringComparer.Ordinal);
            foreach (var media in selected)
            {
                if (media.Schema is { } schema)
                {
                    roots.Add(new(schema, hint, location + "/" + media.ContentType));
                }
            }
        }
    }

    private static bool UsesMethodResponse(ApiResponse response) =>
        response.StatusCode.StartsWith('2') && response.StatusCode is not ("204" or "205");

    private static Task<CodeGenerationResult> RenderAsync(string file, object model, CancellationToken token) =>
        CSharpCodeGenerator.RenderAsync(Templates, file, model, token);

    private static DtoResult Failure(string code, string message) => new([], [new(code, message)]);
    private static DtoDiagnostic ToDiagnostic(CodeGenerationDiagnostic diagnostic) =>
        new(diagnostic.Code.ToString(), OpenApiDiagnosticRedactor.Redact(diagnostic.Message), diagnostic.Template);

    private sealed record Root(ApiSchema Schema, string Hint, string Location);
    private sealed record MethodRequest(EndpointMatch Endpoint, CSharpGenerationOptions? Options);
    private sealed record MethodModel(string Code, bool UsesJson);
    private sealed record DocumentModel(string Namespace, string Code);

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z_0-9]*(\.[A-Za-z_][A-Za-z_0-9]*)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex NamespacePattern();

    [GeneratedRegex(@"\A[A-Za-z0-9]{0,24}\z", RegexOptions.CultureInvariant)]
    private static partial Regex SuffixPattern();
}
