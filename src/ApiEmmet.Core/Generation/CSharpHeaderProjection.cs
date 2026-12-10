using System.Text.Json;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.Core.Generation;

internal sealed class CSharpHeaderProjection(IReadOnlyDictionary<string, ApiSchema> schemas)
{
    private readonly CSharpTypeMapper _mapper = new(schemas, schema => CSharpTypeMapper.GetShapeType(schema) == ApiSchemaType.Object
        ? new("global::System.Text.Json.JsonElement", IsScalar: false) : null);
    private static readonly HashSet<string> HttpDateHeaders = new(StringComparer.OrdinalIgnoreCase)
        { "If-Modified-Since", "If-Unmodified-Since", "Expires", "Last-Modified" };

    public CSharpHeaderParameter Create(ApiParameter parameter, string argument, bool hasBody)
    {
        var name = parameter.Name;
        var content = HttpHeaderRules.IsContent(name);
        if (!HttpHeaderRules.IsToken(name))
        {
            throw new NotSupportedException("A header parameter name must be a valid HTTP token.");
        }

        if (HttpHeaderRules.IsRestricted(name))
        {
            throw Error(name, "Use a safe request or content header name. Transport, framing, and cookie headers are managed separately.");
        }

        if (content && !hasBody)
        {
            throw Error(name, "Declare a request body to use this content header.");
        }

        if (parameter.Style is { } style && !style.Equals("simple", StringComparison.OrdinalIgnoreCase) ||
            parameter.Content.Count > 0 || parameter.AllowReserved)
        {
            throw Error(name, "Use a schema with simple-style header serialization.");
        }

        if (parameter.Schema is not { } schema)
        {
            throw Error(name, "Declare a schema for the header.");
        }

        var shape = ResolveShape(schema, name);
        var type = _mapper.Map(schema);
        var declaration = type.Declaration;
        string serialization;
        string wireShape;
        if (IsScalar(shape, type))
        {
            wireShape = "scalar";
            serialization = $"FormatApiHeaderValue({argument}{(HttpDateHeaders.Contains(name) ? ", true" : "")})";
        }
        else if (shape.Items is { } item && type.Item is { } itemType && IsScalar(ResolveShape(item, name), itemType))
        {
            wireShape = "array";
            serialization = $"string.Join(\",\", global::System.Linq.Enumerable.Select({argument}!, " +
                "part => FormatApiHeaderPart(part, false)))";
        }
        else if (CSharpTypeMapper.GetShapeType(shape) == ApiSchemaType.Object &&
            (shape.Properties.Count > 0 || shape.AdditionalProperties is not null) &&
            shape.Properties.Values.All(property => IsScalar(ResolveShape(property, name), _mapper.Map(property))) &&
            (shape.AdditionalProperties is not { } values || IsScalar(ResolveShape(values, name), _mapper.Map(values))))
        {
            wireShape = "object";
            declaration = "global::System.Collections.Generic.IReadOnlyDictionary<string, object?>";
            serialization = $"FormatApiHeaderObject({argument}!, {(parameter.Explode ? "true" : "false")})";
        }
        else
        {
            throw Error(name, "Use a scalar, an array of scalars, or a flat object with scalar values.");
        }

        if (!parameter.Required && !declaration.EndsWith('?'))
        {
            declaration += "?";
        }

        var declaredDefault = schema.ReferenceSiblings.TryGetValue("default", out var siblingDefault)
            ? siblingDefault.GetRawText() : shape.DefaultValueJson;
        var defaultValue = !parameter.Required && declaration == "bool?" && declaredDefault is "true" or "false"
            ? declaredDefault : null;
        return new(argument, JsonSerializer.Serialize(name), !parameter.Required, content, serialization, declaration,
            defaultValue, wireShape);
    }

    private ApiSchema ResolveShape(ApiSchema schema, string name)
    {
        HashSet<string> references = new(StringComparer.Ordinal);
        while (true)
        {
            if (schema.AllOf.Count != 0 || schema.OneOf.Count != 0 || schema.AnyOf.Count != 0 ||
                schema.HasDiscriminator || schema.Types.Where(type => type != ApiSchemaType.Null).Distinct().Skip(1).Any())
            {
                throw Error(name, "Use a single concrete header schema. Compositions and unions cannot be serialized safely.");
            }

            if (schema.Reference is not { } reference)
            {
                return schema;
            }

            if (references.Count >= 32 || !references.Add(reference) || !schemas.TryGetValue(reference, out schema!))
            {
                throw Error(name, "Resolve the header's schema reference to a nonrecursive type.");
            }
        }
    }

    private static bool IsScalar(ApiSchema schema, CSharpType type) => schema.Format != "binary" &&
        (type.IsScalar || type.Name == "byte[]");

    private static NotSupportedException Error(string name, string message) => new($"Header '{name}': {message}");
}
