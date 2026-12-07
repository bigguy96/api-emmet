using System.Globalization;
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

        var securitySchemes = new Dictionary<string, ApiSecurityScheme>(StringComparer.Ordinal);
        foreach (var (name, scheme) in document.Components?.SecuritySchemes?.AsEnumerable() ?? [])
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (CheckReference(scheme, $"#/components/securitySchemes/{EscapePointerSegment(name)}"))
            {
                securitySchemes.Add(name, new(scheme.Type?.ToString(),
                    (scheme as IOpenApiDescribedElement)?.Description, scheme.Name,
                    MapLocation(scheme.In), scheme.Scheme, scheme.BearerFormat, scheme.OpenIdConnectUrl));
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
                var parameters = new Dictionary<(ApiParameterLocation, string), ApiParameter>(pathParameters);
                foreach (var (key, parameter) in MapParameters(operation.Parameters, $"{pointer}/parameters"))
                {
                    parameters[key] = parameter;
                }

                var tags = operation.Tags?.Select(tag => tag.Reference.Id ?? tag.Name).OfType<string>().ToArray() ?? [];
                var security = operation.Security is null
                    ? documentSecurity
                    : MapSecurity(operation.Security, securitySchemes, $"{pointer}/security");
                operations.Add(new(operation.OperationId, method, path, operation.Summary, operation.Description,
                    tags, parameters.Values.ToArray(), MapRequestBody(operation.RequestBody, $"{pointer}/requestBody"),
                    MapResponses(operation.Responses, $"{pointer}/responses"), security));
            }
        }

        return new(document.Info?.Title ?? string.Empty, document.Info?.Version ?? string.Empty,
            operations.AsReadOnly(), _schemas.AsReadOnly(), securitySchemes.AsReadOnly());
    }

    private Dictionary<(ApiParameterLocation, string), ApiParameter> MapParameters(
        IList<IOpenApiParameter>? source, string pointer)
    {
        var parameters = new Dictionary<(ApiParameterLocation, string), ApiParameter>();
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

            var name = location == ApiParameterLocation.Header ? parameter.Name.ToUpperInvariant() : parameter.Name;
            if (!parameters.TryAdd((location, name), new(parameter.Name, location,
                    (parameter as IOpenApiDescribedElement)?.Description, parameter.Required,
                    parameter.Style?.ToString(), parameter.Explode, parameter.AllowReserved,
                    MapSchema(parameter.Schema, $"{parameterPointer}/schema"),
                    MapContent(parameter.Content, $"{parameterPointer}/content"))))
            {
                AddError($"Duplicate {location} parameter '{parameter.Name}'.", parameterPointer);
            }
        }

        return parameters;
    }

    private ApiRequestBody? MapRequestBody(IOpenApiRequestBody? body, string pointer) =>
        body is not null && CheckReference(body, pointer)
            ? new((body as IOpenApiDescribedElement)?.Description, body.Required,
                MapContent(body.Content, $"{pointer}/content"))
            : null;

    private ApiResponse[] MapResponses(OpenApiResponses? responses, string pointer) =>
        responses?.Where(pair => CheckReference(pair.Value, $"{pointer}/{EscapePointerSegment(pair.Key)}"))
            .Select(pair => new ApiResponse(pair.Key, (pair.Value as IOpenApiDescribedElement)?.Description,
                MapContent(pair.Value.Content, $"{pointer}/{EscapePointerSegment(pair.Key)}/content")))
            .ToArray() ?? [];

    private ApiMediaType[] MapContent(IDictionary<string, IOpenApiMediaType>? content, string pointer) =>
        content?.Where(pair => CheckReference(pair.Value, $"{pointer}/{EscapePointerSegment(pair.Key)}"))
            .Select(pair => new ApiMediaType(pair.Key,
                MapSchema(pair.Value.Schema, $"{pointer}/{EscapePointerSegment(pair.Key)}/schema")))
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

    private void RegisterSchema(string key, IOpenApiSchema schema)
    {
        // Reserve the key before descending so recursive references remain links.
        if (_schemas.TryAdd(key, new()))
        {
            _schemas[key] = MapSchema(schema, key)!;
        }
    }

    private ApiSchema? MapSchema(IOpenApiSchema? schema, string pointer)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (schema is null)
        {
            return null;
        }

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

            return new() { Reference = key, Description = reference.Reference.Description };
        }

        return new()
        {
            Types = MapTypes(schema.Type),
            Format = schema.Format,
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

    private void AddError(string message, string pointer) =>
        diagnostics.Add(new(OpenApiDiagnosticSeverity.Error, message, pointer));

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
