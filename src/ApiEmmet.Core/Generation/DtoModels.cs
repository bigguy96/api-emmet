using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.Core.Generation;

public enum DtoCollection { Array, List }
public enum DtoNaming { PascalCase, Preserve }
public enum DtoLayout { SingleFile, MultipleFiles }
public enum DtoEndpointScope { All, Request, Response }

public sealed record DtoOptions(
    string Namespace = "ApiEmmet.Generated",
    DtoNaming Naming = DtoNaming.PascalCase,
    string Suffix = "",
    DtoCollection Collection = DtoCollection.Array,
    bool XmlDocumentation = true,
    bool SerializationAttributes = true,
    DtoLayout Layout = DtoLayout.SingleFile, GenerationSelection? Selection = null);

public sealed record DtoDiagnostic(string Code, string Message, string? Location = null, bool IsError = true);
public sealed record GeneratedDtoFile(string FileName, string Code);
public sealed record DtoResult(IReadOnlyList<GeneratedDtoFile> Files, IReadOnlyList<DtoDiagnostic> Diagnostics)
{
    public bool Success => Diagnostics.All(diagnostic => !diagnostic.IsError);
}

public sealed record SchemaSummary(string Name, string Key, string? Description, IReadOnlyList<ApiSchemaType> Types,
    int PropertyCount, bool IsEnum);

public static class DtoSchemaCatalog
{
    private const string Prefix = "#/components/schemas/";

    public static IReadOnlyList<SchemaSummary> List(OpenApiSpecification specification, string? query = null) =>
        specification.Schemas.Where(pair => pair.Key.StartsWith(Prefix, StringComparison.Ordinal) &&
                !pair.Key.AsSpan(Prefix.Length).Contains('/'))
            .Select(pair => new SchemaSummary(Name(pair.Key), pair.Key,
                pair.Value.Description is { } description ? OpenApiDiagnosticRedactor.Redact(description) : null,
                pair.Value.Types, pair.Value.Properties.Count, pair.Value.EnumValuesJson.Count > 0))
            .Where(item => string.IsNullOrEmpty(query) || item.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderBy(item => item.Name.Equals(query, StringComparison.OrdinalIgnoreCase) ? 0 :
                query is null || item.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase) ? 1 : 2)
            .ThenBy(item => item.Name, StringComparer.Ordinal).ToArray();

    public static string Name(string key) => key.Split('/')[^1].Replace("~1", "/").Replace("~0", "~");

    public static string? Find(OpenApiSpecification specification, string name)
    {
        var key = name.StartsWith(Prefix, StringComparison.Ordinal) ? name :
            Prefix + name.Replace("~", "~0").Replace("/", "~1");
        return specification.Schemas.ContainsKey(key) ? key : null;
    }
}
