using System.Text;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.Core.Generation;

internal sealed record CSharpType(string Name, bool IsReference = false, bool IsScalar = true,
    bool IsNullable = false, CSharpType? Item = null)
{
    public string Declaration => IsNullable ? $"{Name}?" : Name;
}

internal sealed class CSharpTypeMapper(IReadOnlyDictionary<string, ApiSchema> schemas)
{
    private static readonly CSharpType JsonValue = new("global::System.Text.Json.JsonElement", IsScalar: false);
    private readonly HashSet<string> _activeReferences = new(StringComparer.Ordinal);

    public CSharpType Map(ApiSchema? schema)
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
            var type = MapShape(target, CSharpNames.Identifier(reference.Split('/')[^1], "Model"));
            return type with { IsNullable = type.IsNullable || schema.Types.Contains(ApiSchemaType.Null) };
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

        var types = schema.Types.Where(type => type != ApiSchemaType.Null).Distinct().ToArray();
        var nullable = schema.Types.Contains(ApiSchemaType.Null);
        var type = types is [var single] ? single : InferType(schema, types);
        CSharpType result = type switch
        {
            ApiSchemaType.Boolean => new("bool"),
            ApiSchemaType.Integer => new(schema.Format == "int64" ? "long" : "int"),
            ApiSchemaType.Number => new(schema.Format switch { "float" => "float", "decimal" => "decimal", _ => "double" }),
            ApiSchemaType.String => MapString(schema.Format),
            ApiSchemaType.Array => MapArray(schema),
            ApiSchemaType.Object => MapObject(schema, modelName),
            _ => JsonValue
        };
        return result with { IsNullable = nullable };
    }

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
        return new($"{item.Declaration}[]", IsReference: true, IsScalar: false, Item: item);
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
