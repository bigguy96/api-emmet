using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.Core.Generation;

internal sealed record DtoProperty(string Name, string Type, string WireLiteral, string? Documentation,
    bool Required, bool IgnoreNull, bool ExtensionData, bool Nullable = false);
internal sealed record DtoEnumMember(string Name, string Value);
internal sealed record DtoDeclaration(string Name, string? Documentation, bool Attributes,
    IReadOnlyList<DtoProperty> Properties, IReadOnlyList<DtoEnumMember> Members, bool Numeric);

internal sealed class DtoDependencyResolver(
    OpenApiSpecification specification, DtoOptions options, IReadOnlyDictionary<string, string> names,
    CancellationToken cancellationToken)
{
    public const int ModelLimit = 1024;
    private const int DepthLimit = 64;
    private const int ShapeLimit = 16384;
    private readonly Dictionary<ApiSchema, Model> _models = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<ApiSchema> _visited = new(ReferenceEqualityComparer.Instance);
    private HashSet<string>? _inlineNames;
    private int _shapes;

    public CSharpTypeMapper Mapper => new(specification.Schemas, schema =>
        _models.TryGetValue(schema, out var model)
            ? new(model.Name, IsReference: model.Schema.EnumValuesJson.Count == 0, IsScalar: false) : null,
        options.Collection);

    public void Add(ApiSchema schema, string hint, string location)
    {
        Visit(schema, hint, location, 0);
        Project(location, () => Mapper.Map(schema));
    }

    public IReadOnlyList<DtoDeclaration> Declarations()
    {
        var mapper = Mapper;
        return _models.Values.OrderBy(model => model.Name, StringComparer.Ordinal)
            .Select(model => Project(model.Location, () => Declare(model, mapper))).ToArray();
    }

    public static IReadOnlyDictionary<string, string> AllocateNames(OpenApiSpecification specification, DtoOptions options,
        CancellationToken cancellationToken)
    {
        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ApiClient", "ApiDtos", "ApiEmmetTransfer", "ApiEmmetTransferSupport" };
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var key in specification.Schemas.Keys.Order(StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var raw = DtoSchemaCatalog.Name(key);
            var stem = options.Naming == DtoNaming.Preserve
                ? CSharpNames.Identifier("X" + raw, "X")[1..] : CSharpNames.Identifier(raw, "Model");
            if (stem.Length == 0 || char.IsAsciiDigit(stem[0]))
            {
                stem = "_" + stem;
            }

            stem = stem[..Math.Min(stem.Length, 96)] + options.Suffix;
            names.Add(key, Unique(Safe(stem), reserved));
        }

        return names;
    }

    private void Visit(ApiSchema schema, string hint, string location, int depth)
    {
        CheckLimits(location, depth);
        CheckShape(schema, location);
        if (!_visited.Add(schema))
        {
            return;
        }

        if (schema.Reference is { } reference)
        {
            if (!specification.Schemas.TryGetValue(reference, out var target))
            {
                throw Error(location, $"Resolve the missing schema reference '{reference}'.");
            }

            Visit(target, names[reference], reference, depth + 1);
            return;
        }

        var shape = CSharpTypeMapper.GetShapeType(schema);
        if (schema.EnumValuesJson.Count != 0)
        {
            AddModel(new(Name(hint, location), schema, location, null));
        }
        else if (shape == ApiSchemaType.Object)
        {
            var obj = Flatten(schema, location, depth, new(ReferenceEqualityComparer.Instance));
            if (obj.Properties.Count == 0 && obj.Extra is { } values)
            {
                Visit(values, hint + "Value", location + "/additionalProperties", depth + 1);
            }
            else if (obj.Properties.Count > 0 || !obj.AllowsExtra || names.ContainsKey(location))
            {
                var name = Name(hint, location);
                AddModel(new(name, schema, location, obj));
                foreach (var (key, property) in obj.Properties.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                {
                    Visit(property.Schema, hint + CSharpNames.Identifier(key, "Value"), property.Location, depth + 1);
                }
            }
        }
        else if (shape == ApiSchemaType.Array && schema.Items is { } item)
        {
            Visit(item, hint + "Item", location + "/items", depth + 1);
        }
    }

    private ObjectShape Flatten(ApiSchema schema, string location, int depth, HashSet<ApiSchema> active)
    {
        CheckLimits(location, depth);
        CheckShape(schema, location);
        if (!active.Add(schema))
        {
            throw Error(location, "Break the circular allOf inheritance chain. Recursive properties are supported.");
        }

        try
        {
            if (schema.Reference is { } reference)
            {
                if (schema.ReferenceSiblings.Keys.Any(key => key is not ("title" or "description" or "$comment")))
                {
                    throw Error(location, "Move constraints on allOf references into a supported object branch.");
                }

                return specification.Schemas.TryGetValue(reference, out var target)
                    ? Flatten(target, reference, depth + 1, active)
                    : throw Error(location, $"Resolve the missing allOf reference '{reference}'.");
            }

            if (schema.EnumValuesJson.Count != 0 || schema.Types.Contains(ApiSchemaType.Null) && active.Count > 1 ||
                CSharpTypeMapper.GetShapeType(schema) is not (null or ApiSchemaType.Object))
            {
                throw Error(location, "Compose non-null object branches with allOf.");
            }

            var properties = schema.Properties.ToDictionary(pair => pair.Key, pair => new PropertyShape(pair.Value,
                location + "/properties/" + pair.Key.Replace("~", "~0").Replace("/", "~1")), StringComparer.Ordinal);
            var required = schema.RequiredProperties.ToHashSet(StringComparer.Ordinal);
            foreach (var (branch, index) in schema.AllOf.Select((item, index) => (item, index)))
            {
                var inherited = Flatten(branch, $"{location}/allOf/{index}", depth + 1, active);
                if (!inherited.AllowsExtra || inherited.Extra is not null ||
                    !schema.AdditionalPropertiesAllowed || schema.AdditionalProperties is not null)
                {
                    throw Error(location, "Use open object branches in allOf. Closed or typed additional properties can invalidate inherited members.");
                }

                foreach (var (name, inheritedSchema) in inherited.Properties)
                {
                    if (!properties.TryAdd(name, inheritedSchema) && !Equivalent(properties[name].Schema, inheritedSchema.Schema))
                    {
                        throw Error(location, $"Resolve overlapping constraints for allOf property '{name}'.");
                    }
                }

                required.UnionWith(inherited.Required);
            }

            return new(properties, required, schema.AdditionalPropertiesAllowed, schema.AdditionalProperties);
        }
        finally
        {
            active.Remove(schema);
        }
    }

    private DtoDeclaration Declare(Model model, CSharpTypeMapper mapper)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var description = Documentation(model.Schema.Description);
        if (model.Object is not { } obj)
        {
            var (members, numeric) = EnumMembers(model);
            return new(model.Name, description, options.SerializationAttributes, [], members, numeric);
        }

        if (!obj.Required.IsSubsetOf(obj.Properties.Keys))
        {
            throw Error(model.Location, "Declare a schema for each required property.");
        }

        if (obj.Extra is not null)
        {
            throw Error(model.Location, "Typed additionalProperties together with named properties need a custom converter. Use a dictionary-only schema or untyped additionalProperties.");
        }

        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            model.Name, "Equals", "Finalize", "GetHashCode", "GetType", "MemberwiseClone", "ReferenceEquals", "ToString"
        };
        List<DtoProperty> properties = [];
        foreach (var (key, property) in obj.Properties.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = Unique(CSharpNames.Identifier(key, "Value"), reserved);
            var required = obj.Required.Contains(key);
            var type = Project(property.Location, () => mapper.Map(property.Schema));
            var declaration = required ? type.Declaration : (type with { IsNullable = true }).Declaration;
            if (options.Selection?.Profile == GenerationProfiles.Legacy)
                declaration = LegacyProjection.Type(declaration, mapper);
            properties.Add(new(name, declaration,
                JsonSerializer.Serialize(key), Documentation(property.Schema.Description), required,
                !required && !type.IsNullable, false, type.IsNullable));
        }

        if (obj.AllowsExtra && options.SerializationAttributes)
        {
            properties.Add(new(Unique("AdditionalProperties", reserved),
                options.Selection?.Profile == GenerationProfiles.Legacy
                    ? "global::System.Collections.Generic.Dictionary<string, global::Newtonsoft.Json.Linq.JToken>"
                    : "global::System.Collections.Generic.Dictionary<string, global::System.Text.Json.JsonElement>?",
                "", null, false, false, true));
        }

        return new(model.Name, description, options.SerializationAttributes, properties, [], false);
    }

    private static (DtoEnumMember[] Members, bool Numeric) EnumMembers(Model model)
    {
        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { model.Name, "value__" };
        var values = new SortedDictionary<string, string>(StringComparer.Ordinal);
        JsonValueKind? kind = null;
        foreach (var json in model.Schema.EnumValuesJson)
        {
            using var document = JsonDocument.Parse(json);
            var value = document.RootElement;
            if (value.ValueKind == JsonValueKind.Null && model.Schema.Types.Contains(ApiSchemaType.Null))
            {
                continue;
            }

            if (kind is not null && value.ValueKind != kind ||
                value.ValueKind != JsonValueKind.String && (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out _)))
            {
                throw Error(model.Location, "Use homogeneous strings or signed 64-bit integers for enum values.");
            }

            kind = value.ValueKind;
            var raw = kind == JsonValueKind.String ? value.GetString()! : value.GetInt64().ToString(CultureInfo.InvariantCulture);
            values.TryAdd(raw, kind == JsonValueKind.String ? JsonSerializer.Serialize(raw) :
                raw == "-9223372036854775808" ? "long.MinValue" : raw + "L");
        }

        if (values.Count == 0 || model.Schema.Types.Any(type => type != ApiSchemaType.Null &&
            type != (kind == JsonValueKind.String ? ApiSchemaType.String : ApiSchemaType.Integer)))
        {
            throw Error(model.Location, "Declare enum values matching the schema's string or integer type.");
        }

        return (values.Select(pair => new DtoEnumMember(Unique(CSharpNames.Identifier(
            kind == JsonValueKind.String ? pair.Key : "Value " + pair.Key.Replace("-", "Minus "), "Value"), reserved),
            pair.Value)).ToArray(), kind == JsonValueKind.Number);
    }

    private string? Documentation(string? value)
    {
        if (!options.XmlDocumentation || string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var clean = OpenApiDiagnosticRedactor.Redact(value[..Math.Min(value.Length, 500)]);
        var line = string.Concat(clean.Select(character => char.IsControl(character) || char.IsSurrogate(character) ||
            character is '\u2028' or '\u2029' or '\ufffe' or '\uffff' ? ' ' : character));
        return System.Security.SecurityElement.Escape(line);
    }

    private string Name(string hint, string location)
    {
        if (names.TryGetValue(location, out var name))
        {
            return name;
        }

        var stem = CSharpNames.Identifier(location.StartsWith("#/components/schemas/", StringComparison.Ordinal)
            ? location["#/components/schemas/".Length..].Replace("/properties/", "/") : hint, "Model");
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(location)))[..32];
        _inlineNames ??= names.Values.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Unique(stem[..Math.Min(stem.Length, 64)] + "_" + hash + options.Suffix, _inlineNames);
    }

    private void AddModel(Model model)
    {
        if (_models.Count >= ModelLimit)
        {
            throw Error(model.Location, $"Select fewer schemas. This generation request exceeds {ModelLimit} DTOs.");
        }

        _models.Add(model.Schema, model);
    }

    private void CheckLimits(string location, int depth)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (depth > DepthLimit || ++_shapes > ShapeLimit)
        {
            throw Error(location, "Reduce the depth or size of the DTO dependency graph.");
        }
    }

    private static void CheckShape(ApiSchema schema, string location)
    {
        if (schema.OneOf.Count != 0 || schema.AnyOf.Count != 0 || schema.HasDiscriminator ||
            schema.Types.Where(type => type != ApiSchemaType.Null).Distinct().Skip(1).Any() &&
            CSharpTypeMapper.GetShapeType(schema) is null)
        {
            throw Error(location, "Use a single concrete schema or provide a hand-written DTO for oneOf, anyOf, discriminators, and other unions.");
        }

        if (schema.Format == "binary")
        {
            throw Error(location, "Binary payloads require hand-written handling. Use the byte format for base64 JSON strings.");
        }

        if (schema.AllOf.Count > 0 && (CSharpTypeMapper.GetShapeType(schema) != ApiSchemaType.Object ||
            schema.Types.Contains(ApiSchemaType.Null)))
        {
            throw Error(location, "Use non-null object branches in allOf. Nullable or nonobject compositions require a hand-written DTO.");
        }
    }

    private static bool Equivalent(ApiSchema left, ApiSchema right) => ReferenceEquals(left, right) || left == right ||
        JsonElement.DeepEquals(JsonSerializer.SerializeToElement(left), JsonSerializer.SerializeToElement(right));

    private static string Unique(string stem, HashSet<string> used)
    {
        var name = stem;
        for (var suffix = 2; !used.Add(name); suffix++)
        {
            name = stem + "_" + suffix.ToString(CultureInfo.InvariantCulture);
        }

        return name;
    }

    private static string Safe(string name) => CSharpProjection.IsKeyword(name) ||
        Regex.IsMatch(name, @"\A(?:CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
        ? "Model" + name : name;

    private static T Project<T>(string location, Func<T> action)
    {
        try
        {
            return action();
        }
        catch (Exception exception) when (exception is NotSupportedException or JsonException)
        {
            throw Error(location, exception.Message);
        }
    }

    private static DtoProjectionException Error(string location, string message) =>
        new(OpenApiDiagnosticRedactor.Redact(location), OpenApiDiagnosticRedactor.Redact(message));

    private sealed record PropertyShape(ApiSchema Schema, string Location);
    private sealed record ObjectShape(Dictionary<string, PropertyShape> Properties, HashSet<string> Required,
        bool AllowsExtra, ApiSchema? Extra);
    private sealed record Model(string Name, ApiSchema Schema, string Location, ObjectShape? Object);
}

internal sealed class DtoProjectionException(string location, string message) : Exception(message)
{
    public string Location { get; } = location;
}
