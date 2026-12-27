using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.OpenApi;

namespace ApiEmmet.Core.OpenApi;

internal sealed class OpenApiNormalizer(
    List<OpenApiParseDiagnostic> diagnostics,
    CancellationToken cancellationToken)
{
    private readonly Dictionary<string, ApiSchema> _schemas = new(StringComparer.Ordinal);

    public OpenApiSpecification Normalize(OpenApiDocument document)
    {
        foreach (var (name, schema) in document.Components?.Schemas?.AsEnumerable() ?? [])
        {
            RegisterSchema($"#/components/schemas/{EscapePointerSegment(name)}", schema);
        }

        foreach (var (name, parameter) in document.Components?.Parameters?.AsEnumerable() ?? [])
        {
            if (parameter.In == ParameterLocation.Path && !parameter.Required)
            {
                AddError($"Path parameter '{name}' must be required.",
                    $"#/components/parameters/{EscapePointerSegment(name)}/required",
                    OpenApiDiagnosticCode.NonrequiredPathParameter);
            }
        }

        var securitySchemes = new Dictionary<string, ApiSecurityScheme>(StringComparer.Ordinal);
        foreach (var (name, scheme) in document.Components?.SecuritySchemes?.AsEnumerable() ?? [])
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (CheckReference(scheme, $"#/components/securitySchemes/{EscapePointerSegment(name)}"))
            {
                securitySchemes.Add(name, new(scheme.Type?.ToString(),
                    SafeText((scheme as IOpenApiDescribedElement)?.Description), scheme.Name,
                    MapLocation(scheme.In), scheme.Scheme, scheme.BearerFormat, PublicSecurityUri(scheme.OpenIdConnectUrl))
                {
                    Flows = MapFlows(scheme.Flows)
                });
            }
        }

        var documentSecurity = MapSecurity(document.Security, securitySchemes, "#/security");
        List<ApiOperation> operations = [];
        foreach (var (path, item) in document.Paths ?? [])
        {
            cancellationToken.ThrowIfCancellationRequested();
            var pathPointer = $"#/paths/{EscapePointerSegment(path)}";
            if (!CheckReference(item, pathPointer))
            {
                continue;
            }

            var pathParameters = MapParameters(item.Parameters, $"{pathPointer}/parameters");
            foreach (var (method, operation) in item.Operations ?? [])
            {
                cancellationToken.ThrowIfCancellationRequested();
                var pointer = $"{pathPointer}/{method.Method.ToLowerInvariant()}";
                var parameters = new Dictionary<(ApiParameterLocation, string), (ApiParameter Model, string Pointer)>(
                    pathParameters);
                foreach (var (key, parameter) in MapParameters(operation.Parameters, $"{pointer}/parameters"))
                {
                    parameters[key] = parameter;
                }

                ValidatePathParameters(path, pointer, parameters.Values);
                var tags = operation.Tags?.Select(tag => tag.Reference.Id ?? tag.Name).OfType<string>().ToArray() ?? [];
                var security = operation.Security is null
                    ? documentSecurity
                    : MapSecurity(operation.Security, securitySchemes, $"{pointer}/security");
                operations.Add(new(operation.OperationId, method, path, SafeText(operation.Summary), SafeText(operation.Description),
                    tags, parameters.Values.Select(parameter => parameter.Model).ToArray(),
                    MapRequestBody(operation.RequestBody, $"{pointer}/requestBody"),
                    MapResponses(operation.Responses, $"{pointer}/responses"), security));
            }
        }

        return new(document.Info?.Title ?? string.Empty, document.Info?.Version ?? string.Empty,
            operations.AsReadOnly(), _schemas.AsReadOnly(), securitySchemes.AsReadOnly());
    }

    private void ValidatePathParameters(string path, string operationPointer,
        IEnumerable<(ApiParameter Model, string Pointer)> parameters)
    {
        var placeholders = ApiPathTemplate.Placeholder().Matches(path).Cast<Match>()
            .Select(match => match.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        foreach (var (parameter, pointer) in parameters)
        {
            if (parameter.Location != ApiParameterLocation.Path)
            {
                continue;
            }

            if (!placeholders.Remove(parameter.Name))
            {
                AddError($"Path parameter '{parameter.Name}' has no corresponding placeholder in '{path}'.", pointer,
                    OpenApiDiagnosticCode.ExtraPathParameter);
            }

            if (!parameter.Required)
            {
                AddError($"Path parameter '{parameter.Name}' must be required.", $"{pointer}/required",
                    OpenApiDiagnosticCode.NonrequiredPathParameter);
            }
        }

        foreach (var missing in placeholders.Order(StringComparer.Ordinal))
        {
            AddError($"Path placeholder '{{{missing}}}' has no matching path parameter.", operationPointer,
                OpenApiDiagnosticCode.MissingPathParameter);
        }
    }

    private Dictionary<(ApiParameterLocation, string), (ApiParameter Model, string Pointer)> MapParameters(
        IList<IOpenApiParameter>? source, string pointer)
    {
        var parameters = new Dictionary<(ApiParameterLocation, string), (ApiParameter Model, string Pointer)>();
        if (source is null)
        {
            return parameters;
        }

        for (var index = 0; index < source.Count; index++)
        {
            var parameter = source[index];
            var parameterPointer = $"{pointer}/{index.ToString(CultureInfo.InvariantCulture)}";
            if (!CheckReference(parameter, parameterPointer))
            {
                continue;
            }

            if (string.IsNullOrEmpty(parameter.Name) || MapLocation(parameter.In) is not { } location)
            {
                AddError("A parameter requires a name and a supported location.", parameterPointer);
                continue;
            }

            if (location == ApiParameterLocation.Header && HttpHeaderRules.IsIgnored(parameter.Name))
            {
                continue;
            }

            if (location == ApiParameterLocation.Header && !HttpHeaderRules.IsToken(parameter.Name))
            {
                AddError("A header parameter name must be a valid HTTP token.", parameterPointer);
                continue;
            }

            var name = location == ApiParameterLocation.Header ? parameter.Name.ToUpperInvariant() : parameter.Name;
            var model = new ApiParameter(parameter.Name, location,
                    SafeText((parameter as IOpenApiDescribedElement)?.Description), parameter.Required,
                    parameter.Style?.ToString(), parameter.Explode, parameter.AllowReserved,
                    MapSchema(parameter.Schema, $"{parameterPointer}/schema"),
                    MapContent(parameter.Content, $"{parameterPointer}/content"));
            if (!parameters.TryAdd((location, name), (model, parameterPointer)))
            {
                AddError($"Duplicate {location} parameter '{parameter.Name}'.", parameterPointer);
            }
        }

        return parameters;
    }

    private ApiRequestBody? MapRequestBody(IOpenApiRequestBody? body, string pointer) =>
        body is not null && CheckReference(body, pointer)
            ? new(SafeText((body as IOpenApiDescribedElement)?.Description), body.Required,
                MapContent(body.Content, $"{pointer}/content"))
            : null;

    private ApiResponse[] MapResponses(OpenApiResponses? responses, string pointer) =>
        responses?.Where(pair => CheckReference(pair.Value, $"{pointer}/{EscapePointerSegment(pair.Key)}"))
            .Select(pair => new ApiResponse(pair.Key, SafeText((pair.Value as IOpenApiDescribedElement)?.Description),
                MapContent(pair.Value.Content, $"{pointer}/{EscapePointerSegment(pair.Key)}/content")))
            .ToArray() ?? [];

    private ApiMediaType[] MapContent(IDictionary<string, IOpenApiMediaType>? content, string pointer) =>
        content?.Where(pair => CheckReference(pair.Value, $"{pointer}/{EscapePointerSegment(pair.Key)}"))
            .Select(pair => new ApiMediaType(pair.Key,
                MapSchema(pair.Value.Schema, $"{pointer}/{EscapePointerSegment(pair.Key)}/schema"))
            {
                Encoding = (pair.Value.Encoding?.ToDictionary(item => item.Key, item => new ApiPartEncoding(
                    item.Value.ContentType, item.Value.Style?.ToString(), item.Value.Explode,
                    item.Value.AllowReserved == true || item.Value.Headers?.Count > 0 ||
                    item.Value.Encoding?.Count > 0 || item.Value.ItemEncoding is not null ||
                    item.Value.PrefixEncoding?.Count > 0), StringComparer.Ordinal) ?? []).AsReadOnly()
            })
            .ToArray() ?? [];

    private ApiSecurityAlternative[] MapSecurity(
        IList<OpenApiSecurityRequirement>? security,
        IReadOnlyDictionary<string, ApiSecurityScheme> schemes,
        string pointer) =>
        security?.Select((alternative, index) => new ApiSecurityAlternative(alternative.Select(pair =>
        {
            var id = pair.Key.Reference.Id ?? string.Empty;
            if (!schemes.ContainsKey(id))
            {
                AddError($"Security requirement references an undefined scheme '{id}'.", $"{pointer}/{index}");
            }

            return new ApiSecurityRequirement(id, pair.Value?.ToArray() ?? []);
        }).ToArray())).ToArray() ?? [];

    private static ApiOAuthFlow[] MapFlows(OpenApiOAuthFlows? flows) =>
        new (string Name, OpenApiOAuthFlow? Flow)[]
        {
            ("authorizationCode", flows?.AuthorizationCode), ("clientCredentials", flows?.ClientCredentials),
            ("implicit", flows?.Implicit), ("password", flows?.Password)
        }.Where(item => item.Flow is not null)
         .Select(item => new ApiOAuthFlow(item.Name, PublicSecurityUri(item.Flow!.AuthorizationUrl),
             PublicSecurityUri(item.Flow.TokenUrl), item.Flow.Scopes?.Keys.Order(StringComparer.Ordinal).ToArray() ?? []))
         .ToArray();

    private static string? SafeText(string? text) => text is null ? null : OpenApiDiagnosticRedactor.Redact(text);

    private static Uri? PublicSecurityUri(Uri? uri)
    {
        if (uri is null)
        {
            return null;
        }

        if (uri.IsAbsoluteUri)
        {
            return uri.Scheme is "https" or "http"
                ? new UriBuilder(uri) { UserName = "", Password = "", Query = "", Fragment = "" }.Uri : null;
        }

        var relative = uri.OriginalString.Split('?', '#')[0];
        return relative.StartsWith("//", StringComparison.Ordinal) || relative.Length == 0
            ? null : new Uri(relative, UriKind.Relative);
    }

    private void RegisterSchema(string key, IOpenApiSchema schema)
    {
        // Reserve the key before descending so recursive references remain links.
        if (_schemas.TryAdd(key, new()))
        {
            _schemas[key] = MapSchema(schema, key)!;
        }
    }

    private int _schemaDepth;

    private ApiSchema? MapSchema(IOpenApiSchema? schema, string pointer)
    {
        if (schema == null) return null;
        if (_schemaDepth >= 128)
        {
            AddError("Reduce the nested schema or reference depth to at most 128 levels.", pointer);
            return new();
        }
        _schemaDepth++;
        try { return MapShape(schema, pointer); }
        finally { _schemaDepth--; }
    }

    private ApiSchema MapShape(IOpenApiSchema schema, string pointer)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (schema is OpenApiSchemaReference reference)
        {
            var key = reference.Reference.ReferenceV3;
            if (string.IsNullOrEmpty(key))
            {
                AddError("The schema reference is missing its target.", pointer);
            }
            else if (reference.Reference.IsExternal)
            {
                AddError($"External schema reference '{key}' is unsupported.", pointer);
            }
            else if (!_schemas.ContainsKey(key))
            {
                if (reference.Target is { } target)
                {
                    RegisterSchema(key, target);
                }
                else
                {
                    AddError($"Could not resolve schema reference '{key}'.", pointer);
                }
            }

            return new()
            {
                Reference = key,
                Description = reference.Reference.Description,
                Types = MapTypes(reference.Reference.SchemaType),
                ReferenceSiblings = ReadReferenceSiblings(reference.Reference)
            };
        }

        return new()
        {
            Types = MapTypes(schema.Type),
            Format = schema.Format,
            ContentEncoding = (schema as IOpenApiSchemaMissingProperties)?.ContentEncoding,
            ContentMediaType = (schema as IOpenApiSchemaMissingProperties)?.ContentMediaType,
            Description = (schema as IOpenApiDescribedElement)?.Description,
            Items = MapSchema(schema.Items, $"{pointer}/items"),
            Properties = (schema.Properties?.ToDictionary(pair => pair.Key,
                pair => MapSchema(pair.Value, $"{pointer}/properties/{EscapePointerSegment(pair.Key)}")!,
                StringComparer.Ordinal) ?? []).AsReadOnly(),
            RequiredProperties = schema.Required?.ToArray() ?? [],
            AdditionalPropertiesAllowed = schema.AdditionalPropertiesAllowed,
            AdditionalProperties = MapSchema(schema.AdditionalProperties, $"{pointer}/additionalProperties"),
            AllOf = MapComposition(schema.AllOf, $"{pointer}/allOf"),
            AnyOf = MapComposition(schema.AnyOf, $"{pointer}/anyOf"),
            OneOf = MapComposition(schema.OneOf, $"{pointer}/oneOf"),
            HasDiscriminator = schema.Discriminator is not null,
            EnumValuesJson = schema.Enum?.Select(value => value?.ToJsonString() ?? "null").ToArray() ?? [],
            DefaultValueJson = schema.Default?.ToJsonString(),
            Minimum = schema.Minimum,
            Maximum = schema.Maximum,
            MinLength = schema.MinLength,
            MaxLength = schema.MaxLength,
            Pattern = schema.Pattern
        };
    }

    private ApiSchema[] MapComposition(IList<IOpenApiSchema>? schemas, string pointer) =>
        schemas?.Select((schema, index) => MapSchema(schema, $"{pointer}/{index}")!).ToArray() ?? [];

    private static IReadOnlyDictionary<string, JsonElement> ReadReferenceSiblings(JsonSchemaReference reference)
    {
        // Serialize the reference object itself. Its properties describe the siblings, without reading the target.
        using var text = new StringWriter(CultureInfo.InvariantCulture);
        reference.SerializeAsV31(new OpenApiJsonWriter(text));
        using var json = JsonDocument.Parse(text.ToString());
        var siblings = json.RootElement.EnumerateObject().Where(property => property.Name != "$ref")
            .ToDictionary(property => property.Name, property => property.Value.Clone(), StringComparer.Ordinal);
        // OpenAPI.NET retains unrecognized JSON Schema keywords but does not serialize them on a 3.1 reference.
        foreach (var (key, value) in reference.UnrecognizedKeywords?.AsEnumerable() ?? [])
        {
            siblings.TryAdd(key, JsonSerializer.SerializeToElement(value));
        }

        return siblings.AsReadOnly();
    }

    private static ApiSchemaType[] MapTypes(JsonSchemaType? type)
    {
        if (type is not { } flags)
        {
            return [];
        }

        return Enum.GetValues<JsonSchemaType>().Where(flag => flags.HasFlag(flag))
            .Select(flag => Enum.Parse<ApiSchemaType>(flag.ToString())).ToArray();
    }

    private bool CheckReference(object value, string pointer)
    {
        if (value is IOpenApiReferenceHolder { UnresolvedReference: true })
        {
            AddError("Could not resolve the OpenAPI reference. External documents are not loaded.", pointer);
            return false;
        }

        return true;
    }

    private void AddError(string message, string pointer, OpenApiDiagnosticCode? code = null) =>
        diagnostics.Add(new(OpenApiDiagnosticSeverity.Error, message, pointer) { Code = code });

    private static ApiParameterLocation? MapLocation(ParameterLocation? location) => location switch
    {
        ParameterLocation.Path => ApiParameterLocation.Path,
        ParameterLocation.Query => ApiParameterLocation.Query,
        ParameterLocation.Header => ApiParameterLocation.Header,
        ParameterLocation.Cookie => ApiParameterLocation.Cookie,
        ParameterLocation.QueryString => ApiParameterLocation.QueryString,
        _ => null
    };

    private static string EscapePointerSegment(string value) => value.Replace("~", "~0").Replace("/", "~1");
}
