namespace ApiEmmet.Core.Generation;

public enum CSharpAuthenticationMode
{
    RequestCallback,
    HttpClientHandler
}

public sealed record CSharpGenerationOptions(
    CSharpAuthenticationMode Authentication = CSharpAuthenticationMode.RequestCallback);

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
}

public sealed record CSharpQueryParameter(
    string Name, string WireNameLiteral, bool Optional, bool IsCollection, bool Explode);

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
    IReadOnlyList<IReadOnlyList<CSharpAuthenticationRequirement>> Alternatives);

public sealed record CSharpAuthenticationRequirement(string SchemeId, IReadOnlyList<string> Scopes);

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
