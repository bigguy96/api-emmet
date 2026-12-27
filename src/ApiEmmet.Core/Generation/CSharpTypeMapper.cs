using System.Text;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.Core.Generation;

internal sealed record CSharpType(string Name, bool IsReference = false, bool IsScalar = true,
    bool IsNullable = false, CSharpType? Item = null)
{
    public string Declaration => IsNullable ? $"{Name}?" : Name;
    public IReadOnlyList<ApiSchemaType> DeclaredTypes { get; init; } = [];
}

internal sealed class CSharpTypeMapper(IReadOnlyDictionary<string, ApiSchema> schemas,
    Func<ApiSchema, CSharpType?>? projectModel = null, DtoCollection collection = DtoCollection.Array)
{
    internal HashSet<string> EnumNames { get; } = new();
    private static readonly CSharpType JsonValue = new("global::System.Text.Json.JsonElement", IsScalar: false);
    private static readonly HashSet<string> ReferenceAnnotations = new(StringComparer.Ordinal)
    {
        "type", "$comment", "title", "description", "default", "example", "examples", "deprecated",
        "readOnly", "writeOnly", "externalDocs", "xml"
    };
    private readonly HashSet<string> _activeReferences = new(StringComparer.Ordinal);

    private int _depth;

    public CSharpType Map(ApiSchema? schema)
    {
        if (_depth >= 128)
            throw new NotSupportedException("Reduce the schema type nesting or alias chain to at most 128 levels.");
        _depth++;
        try { return MapCore(schema); }
        finally { _depth--; }
    }

    private CSharpType MapCore(ApiSchema? schema)
    {
        if (schema is null)
        {
            return JsonValue;
        }

        if (schema.Reference is not { } reference)
        {
            return MapShape(schema);
        }

        if (!schemas.TryGetValue(reference, out var target))
        {
            throw new NotSupportedException($"Schema reference '{reference}' could not be resolved.");
        }

        if (!_activeReferences.Add(reference))
        {
            throw new NotSupportedException($"Schema reference '{reference}' contains a recursive collection or alias.");
        }

        try
        {
            var modelName = DtoName(reference);
            var type = MapShape(target, modelName);
            if (projectModel is null && target.Reference is null && type.Name == modelName)
            {
                CheckDtoName(reference, modelName);
            }

            var unsupported = schema.ReferenceSiblings.Keys.Where(key => !ReferenceAnnotations.Contains(key))
                .Order(StringComparer.Ordinal).ToArray();
            if (unsupported.Length != 0)
            {
                throw new NotSupportedException(
                    $"Schema reference '{reference}' has unsupported sibling constraints: {string.Join(", ", unsupported)}.");
            }

            if (schema.Types.Count == 0 && !schema.ReferenceSiblings.ContainsKey("type"))
            {
                return type;
            }

            var intersection = type.DeclaredTypes.Intersect(schema.Types).ToArray();
            if (type.DeclaredTypes.Count == 0 || intersection.Length == 0 ||
                type.DeclaredTypes.Any(declared => declared != ApiSchemaType.Null && !intersection.Contains(declared)))
            {
                throw new NotSupportedException(
                    $"Schema reference '{reference}' has a sibling type constraint beyond supported nullability narrowing.");
            }

            return type with { IsNullable = intersection.Contains(ApiSchemaType.Null), DeclaredTypes = intersection };
        }
        finally
        {
            _activeReferences.Remove(reference);
        }
    }

    private CSharpType MapShape(ApiSchema schema, string? modelName = null)
    {
        if (schema.Reference is not null)
        {
            return Map(schema);
        }

        var type = GetShapeType(schema);
        var nullable = schema.Types.Contains(ApiSchemaType.Null);
        CSharpType result = projectModel?.Invoke(schema) ?? (type switch
        {
            ApiSchemaType.Boolean => new("bool"),
            ApiSchemaType.Integer => new(schema.Format == "int64" ? "long" : "int"),
            ApiSchemaType.Number => new(schema.Format switch { "float" => "float", "decimal" => "decimal", _ => "double" }),
            ApiSchemaType.String => MapString(schema.ContentEncoding == "base64" ? "byte" : schema.Format),
            ApiSchemaType.Array => MapArray(schema),
            ApiSchemaType.Object => MapObject(schema, projectModel is null ? modelName : null),
            _ => JsonValue
        });
        if (!result.IsReference && schema.EnumValuesJson.Count != 0) EnumNames.Add(result.Name);
        IReadOnlyList<ApiSchemaType> declared = schema.Types;
        if (projectModel is not null && declared.Count == 0 && type is { } inferred)
        {
            declared = [inferred];
        }

        return result with { IsNullable = nullable, DeclaredTypes = declared };
    }

    internal static ApiSchemaType? GetShapeType(ApiSchema schema)
    {
        var types = schema.Types.Where(type => type != ApiSchemaType.Null).Distinct().ToArray();
        return types is [var single] ? single : InferType(schema, types);
    }

    private void CheckDtoName(string reference, string modelName)
    {
        var otherReferences = schemas.Where(pair => pair.Key != reference && pair.Value.Reference is null &&
                GetShapeType(pair.Value) == ApiSchemaType.Object &&
                (pair.Value.Properties.Count != 0 || pair.Value.AdditionalProperties is null) &&
                DtoName(pair.Key) == modelName)
            .Select(pair => pair.Key).Order(StringComparer.Ordinal).ToArray();
        if (otherReferences.Length > 0)
        {
            throw new NotSupportedException(
                $"Schemas '{reference}' and '{string.Join("', '", otherReferences)}' share the C# DTO name '{modelName}'. " +
                "Rename the schema components to distinct C# names.");
        }
    }

    private static string DtoName(string reference) => CSharpNames.Identifier(reference.Split('/')[^1], "Model");

    private static ApiSchemaType? InferType(ApiSchema schema, ApiSchemaType[] types)
    {
        // ASP.NET Core's OpenAPI document allows JSON numbers to arrive as strings.
        if (types.Length == 2 && types.Contains(ApiSchemaType.String))
        {
            if (types.Contains(ApiSchemaType.Integer) && schema.Format is "int32" or "int64")
            {
                return ApiSchemaType.Integer;
            }

            if (types.Contains(ApiSchemaType.Number) && schema.Format is "float" or "double" or "decimal")
            {
                return ApiSchemaType.Number;
            }
        }

        if (types.Length != 0)
        {
            return null;
        }

        if (schema.EnumValuesJson.Count > 0 && schema.EnumValuesJson.All(value => value.StartsWith('"')))
        {
            return ApiSchemaType.String;
        }

        if (schema.Items is not null)
        {
            return ApiSchemaType.Array;
        }

        return schema.Properties.Count > 0 || schema.AdditionalProperties is not null || schema.AllOf.Count > 0
            ? ApiSchemaType.Object
            : null;
    }

    private static CSharpType MapString(string? format) => format switch
    {
        "date" => new("global::System.DateOnly"),
        "date-time" => new("global::System.DateTimeOffset"),
        "time" => new("global::System.TimeOnly"),
        "duration" => new("global::System.TimeSpan"),
        "uuid" => new("global::System.Guid"),
        "byte" => new("byte[]", IsReference: true, IsScalar: false),
        _ => new("string", IsReference: true)
    };

    private CSharpType MapArray(ApiSchema schema)
    {
        var item = Map(schema.Items);
        var name = collection == DtoCollection.List
            ? $"global::System.Collections.Generic.List<{item.Declaration}>" : $"{item.Declaration}[]";
        return new(name, IsReference: true, IsScalar: false, Item: item);
    }

    private CSharpType MapObject(ApiSchema schema, string? modelName)
    {
        if (schema.Properties.Count == 0 && schema.AdditionalProperties is { } values)
        {
            return new($"global::System.Collections.Generic.Dictionary<string, {Map(values).Declaration}>",
                IsReference: true, IsScalar: false);
        }

        return modelName is null ? JsonValue : new(modelName, IsReference: true, IsScalar: false);
    }
}

internal static class CSharpNames
{
    public static string Identifier(string value, string fallback, bool camelCase = false)
    {
        var name = new StringBuilder(value.Length);
        var capitalize = true;
        foreach (var character in value)
        {
            if (!char.IsAsciiLetterOrDigit(character))
            {
                capitalize = true;
                continue;
            }

            if (name.Length == 0 && char.IsAsciiDigit(character))
            {
                name.Append('_');
            }

            name.Append(capitalize
                ? (camelCase && name.Length == 0 ? char.ToLowerInvariant(character) : char.ToUpperInvariant(character))
                : character);
            capitalize = false;
        }

        return name.Length == 0 ? fallback : name.ToString();
    }
}
