namespace ApiEmmet.Core.Generation;

public enum CSharpAuthenticationMode
{
    RequestCallback,
    HttpClientHandler,
    CredentialProvider
}

public enum TransferStreamOwnership { Preserve, Transfer }
public enum DownloadStrategy { Destination, Owned }

public sealed record CSharpGenerationOptions(
    CSharpAuthenticationMode Authentication = CSharpAuthenticationMode.RequestCallback)
{
    public GenerationSelection? Selection { get; init; }
    public int? AuthenticationAlternative { get; init; }
    public string CredentialProviderName { get; init; } = "getCredential";
    public bool IncludeOptionalHeaders { get; init; } = true;
    public string? RequestMediaType { get; init; }
    public string? ResponseMediaType { get; init; }
    public TransferStreamOwnership StreamOwnership { get; init; }
    public DownloadStrategy DownloadStrategy { get; init; }
    public bool IncludeDownloadMetadata { get; init; }
    public string FileInputName { get; init; } = "UploadFile";
    internal string TransferNamespace { get; init; } = "ApiEmmet.Transfer";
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
    public CSharpTransferBody? TransferBody { get; init; }
    public string? TransferRequestCode { get; init; }
    public string? TransferResponseCode { get; init; }
    public string TransferNamespace { get; init; } = "";
    public string FileInputName { get; init; } = "";
    public IReadOnlyList<string> BinaryMediaLiterals { get; init; } = [];
    public bool UsesTransferSupport => TransferBody?.UsesStreams == true || Response.ReturnsOwned;
    public bool ValidateResponseMedia { get; init; }
    public bool HasHeaderParts => HeaderParameters.Any(header => header.Shape is "array" or "object");
    public bool HasHeaderObjects => HeaderParameters.Any(header => header.Shape == "object");
}

public sealed record CSharpQueryParameter(
    string Name, string WireNameLiteral, bool Optional, bool IsCollection, bool Explode);

public sealed record CSharpHeaderParameter(string Name, string WireNameLiteral, bool Optional, bool Content,
    string Serialization, string Type, string? DefaultValue, string Shape);

public sealed record CSharpMethodArgument(string Type, string Name, string? DefaultValue = null);

public sealed record CSharpJsonBody(string MediaTypeLiteral, bool Optional);
public sealed record CSharpTransferBody(string Kind, string MediaTypeLiteral, bool Optional, bool OwnsStreams,
    IReadOnlyList<CSharpFormField> Fields)
{
    public bool UsesStreams => Kind == "binary" || Fields.Any(part => part.Kind == "file");
    public bool FormatsPrimitives => Fields.Any(part => part.Kind == "primitive");
    public bool HasJoinedArray => Fields.Any(part => part.Multiple && !part.Explode);
    public string PresenceExpression => Fields.Count == 0 ? "body is not null" :
        string.Join(" || ", Fields.Select(part => $"{part.Name} is not null"));
}
public sealed record CSharpFormField(string Name, string WireLiteral, string Kind, bool Required, bool CanOmit,
    bool Multiple, bool Explode, string? MediaLiteral, bool AllowsRuntimeMediaType);

public sealed record CSharpResponse(
    string? Type, string? JsonType, bool RejectNull, string? ConditionForEmptyResponse,
    IReadOnlyList<string> MediaTypeLiterals)
{
    public bool HasBody => Type is not null;
    public string Kind { get; init; } = "json";
    public bool IsTransfer => Kind != "json";
    public bool ReturnsOwned { get; init; }
    public bool IncludesMetadata { get; init; }
    public IReadOnlyList<string> MediaNameLiterals { get; init; } = [];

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
    public GeneratedDtoFile? SupportFile { get; init; }
    internal string? SupportDeclarations { get; init; }
    internal bool UsesProvider { get; init; }
    internal bool UsesJsonOptions { get; init; }
}
