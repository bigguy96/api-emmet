using System.Text.Json;

namespace ApiEmmet.Core.OpenApi;

public sealed record OpenApiSpecification(
    string Title,
    string Version,
    IReadOnlyList<ApiOperation> Operations,
    IReadOnlyDictionary<string, ApiSchema> Schemas,
    IReadOnlyDictionary<string, ApiSecurityScheme> SecuritySchemes);

public sealed record ApiOperation(
    string? OperationId,
    HttpMethod Method,
    string Path,
    string? Summary,
    string? Description,
    IReadOnlyList<string> Tags,
    IReadOnlyList<ApiParameter> Parameters,
    ApiRequestBody? RequestBody,
    IReadOnlyList<ApiResponse> Responses,
    IReadOnlyList<ApiSecurityAlternative> Security);

public enum ApiParameterLocation { Path, Query, Header, Cookie, QueryString }

public sealed record ApiParameter(
    string Name,
    ApiParameterLocation Location,
    string? Description,
    bool Required,
    string? Style,
    bool Explode,
    bool AllowReserved,
    ApiSchema? Schema,
    IReadOnlyList<ApiMediaType> Content);

public sealed record ApiRequestBody(string? Description, bool Required, IReadOnlyList<ApiMediaType> Content);

// StatusCode can also be a range such as "2XX" or the fallback "default".
public sealed record ApiResponse(string StatusCode, string? Description, IReadOnlyList<ApiMediaType> Content);

public sealed record ApiMediaType(string ContentType, ApiSchema? Schema)
{
    public IReadOnlyDictionary<string, ApiPartEncoding> Encoding { get; init; } =
        new Dictionary<string, ApiPartEncoding>();
}

public sealed record ApiPartEncoding(string? ContentType, string? Style, bool? Explode, bool UnsupportedOptions);

public enum ApiSchemaType { Null, Boolean, Integer, Number, String, Object, Array }

public sealed record ApiSchema
{
    /// <summary>A reference key in <see cref="OpenApiSpecification.Schemas"/>.</summary>
    public string? Reference { get; init; }
    /// <summary>Keywords declared alongside a Schema Object reference, separate from its target.</summary>
    public IReadOnlyDictionary<string, JsonElement> ReferenceSiblings { get; init; } =
        new Dictionary<string, JsonElement>().AsReadOnly();
    public IReadOnlyList<ApiSchemaType> Types { get; init; } = [];
    public string? Format { get; init; }
    public string? ContentEncoding { get; init; }
    public string? ContentMediaType { get; init; }
    public string? Description { get; init; }
    public ApiSchema? Items { get; init; }
    public IReadOnlyDictionary<string, ApiSchema> Properties { get; init; } =
        new Dictionary<string, ApiSchema>();
    public IReadOnlyList<string> RequiredProperties { get; init; } = [];
    public bool AdditionalPropertiesAllowed { get; init; } = true;
    public ApiSchema? AdditionalProperties { get; init; }
    public IReadOnlyList<ApiSchema> AllOf { get; init; } = [];
    public IReadOnlyList<ApiSchema> AnyOf { get; init; } = [];
    public IReadOnlyList<ApiSchema> OneOf { get; init; } = [];
    public bool HasDiscriminator { get; init; }
    public IReadOnlyList<string> EnumValuesJson { get; init; } = [];
    public string? DefaultValueJson { get; init; }
    public string? Minimum { get; init; }
    public string? Maximum { get; init; }
    public int? MinLength { get; init; }
    public int? MaxLength { get; init; }
    public string? Pattern { get; init; }
}

// Alternatives are ORed. Within one alternative all schemes are required.
// An empty alternative allows anonymous access.
public sealed record ApiSecurityAlternative(IReadOnlyList<ApiSecurityRequirement> Requirements);

public sealed record ApiSecurityRequirement(string SchemeId, IReadOnlyList<string> Scopes);

public sealed record ApiSecurityScheme(
    string? Type,
    string? Description,
    string? Name,
    ApiParameterLocation? Location,
    string? Scheme,
    string? BearerFormat,
    Uri? OpenIdConnectUrl)
{
    public IReadOnlyList<ApiOAuthFlow> Flows { get; init; } = [];
}

public sealed record ApiOAuthFlow(string Kind, Uri? AuthorizationUrl, Uri? TokenUrl, IReadOnlyList<string> Scopes);
