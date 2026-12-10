namespace ApiEmmet.Core.Generation;

public enum CSharpAuthenticationMode
{
    RequestCallback,
    HttpClientHandler,
    CredentialProvider
}

public sealed record CSharpGenerationOptions(
    CSharpAuthenticationMode Authentication = CSharpAuthenticationMode.RequestCallback)
{
    public int? AuthenticationAlternative { get; init; }
    public string CredentialProviderName { get; init; } = "getCredential";
    public bool IncludeOptionalHeaders { get; init; } = true;
}

public sealed record CSharpTemplateContext(
    string MethodName,
    string HttpMethod,
    string PathExpression,
    bool HasPathParameters,
    IReadOnlyList<CSharpQueryParameter> QueryParameters,
    IReadOnlyList<CSharpMethodArgument> MethodArguments,
    CSharpJsonBody? Body,
    CSharpResponse Response,
    CSharpAuthentication Authentication,
    string? RequestCode = null)
{
    public bool UsesGeneratedDtos { get; init; }
    public IReadOnlyList<CSharpHeaderParameter> HeaderParameters { get; init; } = [];
    public string? HeaderCode { get; init; }
    public string? ProviderCode { get; init; }
    public bool HasHeaderParts => HeaderParameters.Any(header => header.Shape is "array" or "object");
    public bool HasHeaderObjects => HeaderParameters.Any(header => header.Shape == "object");
}

public sealed record CSharpQueryParameter(
    string Name, string WireNameLiteral, bool Optional, bool IsCollection, bool Explode);

public sealed record CSharpHeaderParameter(string Name, string WireNameLiteral, bool Optional, bool Content,
    string Serialization, string Type, string? DefaultValue, string Shape);

public sealed record CSharpMethodArgument(string Type, string Name, string? DefaultValue = null);

public sealed record CSharpJsonBody(string MediaTypeLiteral, bool Optional);

public sealed record CSharpResponse(
    string? Type, string? JsonType, bool RejectNull, string? ConditionForEmptyResponse,
    IReadOnlyList<string> MediaTypeLiterals)
{
    public bool HasBody => Type is not null;

    public string ReturnType => HasBody
        ? $"global::System.Threading.Tasks.Task<{Type}>"
        : "global::System.Threading.Tasks.Task";
}

public sealed record CSharpAuthentication(
    bool UseCallback,
    bool Required,
    IReadOnlyList<IReadOnlyList<CSharpAuthenticationRequirement>> Alternatives)
{
    public string? ProviderName { get; init; }
    public IReadOnlyList<CSharpCredentialRequirement> Credentials { get; init; } = [];
    public bool UsesCredentialProvider => Credentials.Count != 0;
    public bool HasQueryKey => Credentials.Any(requirement => requirement.Kind == nameof(ApiCredentialKind.ApiKeyQuery));
    public bool HasCookieKey => Credentials.Any(requirement => requirement.Kind == nameof(ApiCredentialKind.ApiKeyCookie));
    public bool HasHeaderKey => Credentials.Any(requirement => requirement.Kind == nameof(ApiCredentialKind.ApiKeyHeader));
}

public sealed record CSharpAuthenticationRequirement(string SchemeId, IReadOnlyList<string> Scopes);
public sealed record CSharpCredentialRequirement(string Kind, string SchemeLiteral, string? NameLiteral, string ScopeExpression);

public enum CodeGenerationErrorCode
{
    InvalidTemplateName,
    TemplateLoad,
    TemplateParse,
    TemplateRender,
    UnsupportedOperation
}

public sealed record CodeGenerationDiagnostic(CodeGenerationErrorCode Code, string Message, string? Template = null);

public sealed record CodeGenerationResult(string? Code, IReadOnlyList<CodeGenerationDiagnostic> Diagnostics)
{
    public bool Success => Code is not null;
}
