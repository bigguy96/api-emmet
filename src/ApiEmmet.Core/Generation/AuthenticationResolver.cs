using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.Core.Generation;

public enum ApiCredentialKind { Unsupported, Bearer, Basic, ApiKeyHeader, ApiKeyQuery, ApiKeyCookie, OAuth2, OpenIdConnect }

public sealed record AuthenticationScheme(
    string Id, ApiCredentialKind Kind, string? Type, string? Scheme, string? Name, ApiParameterLocation? Location,
    string? BearerFormat, Uri? OpenIdConnectUrl, IReadOnlyList<ApiOAuthFlow> Flows, string? ProviderDiagnostic);
public sealed record ResolvedAuthenticationRequirement(AuthenticationScheme Scheme, IReadOnlyList<string> Scopes);
public sealed record ResolvedAuthenticationAlternative(int Index, IReadOnlyList<ResolvedAuthenticationRequirement> Requirements,
    IReadOnlyList<string> ProviderDiagnostics)
{
    public bool Anonymous => Requirements.Count == 0;
    public bool ProviderSupported => ProviderDiagnostics.Count == 0;
}

/// <summary>Interprets effective security for metadata and reusable C# generation.</summary>
public static class AuthenticationResolver
{
    public static IReadOnlyList<CSharpAuthenticationMode> Strategies { get; } =
        Array.AsReadOnly(Enum.GetValues<CSharpAuthenticationMode>());

    public static IReadOnlyList<AuthenticationScheme> Schemes(OpenApiSpecification specification) =>
        specification.SecuritySchemes.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => Describe(pair.Key, pair.Value)).ToArray();

    public static IReadOnlyList<ResolvedAuthenticationAlternative> Resolve(EndpointMatch endpoint,
        bool includeOptionalHeaders = true) =>
        Resolve(endpoint.Api.Specification, endpoint.Operation, includeOptionalHeaders);

    internal static IReadOnlyList<ResolvedAuthenticationAlternative> Resolve(OpenApiSpecification specification,
        ApiOperation operation, bool includeOptionalHeaders)
    {
        var headers = operation.Parameters.Where(parameter => parameter.Location == ApiParameterLocation.Header &&
            !HttpHeaderRules.IsIgnored(parameter.Name) && (parameter.Required || includeOptionalHeaders))
            .Select(parameter => parameter.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var query = operation.Parameters.Where(parameter => parameter.Location == ApiParameterLocation.Query)
            .Select(parameter => parameter.Name).ToHashSet(StringComparer.Ordinal);
        return operation.Security.Select((alternative, index) =>
            ResolveAlternative(alternative, index, specification.SecuritySchemes, headers, query)).ToArray();
    }

    private static ResolvedAuthenticationAlternative ResolveAlternative(ApiSecurityAlternative alternative, int index,
        IReadOnlyDictionary<string, ApiSecurityScheme> schemes, HashSet<string> headers, HashSet<string> query)
    {
        var occupiedHeaders = new HashSet<string>(headers, StringComparer.OrdinalIgnoreCase);
        var occupiedQuery = new HashSet<string>(query, StringComparer.Ordinal);
        var occupiedCookies = new HashSet<string>(StringComparer.Ordinal);
        var requirements = new List<ResolvedAuthenticationRequirement>();
        var diagnostics = new List<string>();
        foreach (var item in alternative.Requirements)
        {
            var scheme = Describe(item.SchemeId, schemes.GetValueOrDefault(item.SchemeId));
            var scopes = item.Scopes.Select(SafeMetadata).ToArray();
            requirements.Add(new(scheme, scopes));
            if (scheme.ProviderDiagnostic is { } problem)
            {
                diagnostics.Add(problem);
                continue;
            }

            if (!scopes.SequenceEqual(item.Scopes, StringComparer.Ordinal))
            {
                diagnostics.Add($"Security scheme '{scheme.Id}' contains an unsafe scope or role name.");
                continue;
            }

            var unique = scheme.Kind switch
            {
                ApiCredentialKind.ApiKeyHeader => occupiedHeaders.Add(scheme.Name!),
                ApiCredentialKind.ApiKeyQuery => occupiedQuery.Add(scheme.Name!),
                ApiCredentialKind.ApiKeyCookie => occupiedCookies.Add(scheme.Name!),
                _ => occupiedHeaders.Add("Authorization")
            };
            if (!unique)
            {
                diagnostics.Add($"Security scheme '{item.SchemeId}' conflicts with a parameter or another scheme in alternative {index}.");
            }

            if (scheme.Kind == ApiCredentialKind.OAuth2 && !scheme.Flows.Any(flow =>
                item.Scopes.All(scope => flow.Scopes.Contains(scope, StringComparer.Ordinal))))
            {
                diagnostics.Add($"Declare a flow with the required scopes for OAuth scheme '{item.SchemeId}'.");
            }
        }

        return new(index, requirements, diagnostics.Select(OpenApiDiagnosticRedactor.Redact).ToArray());
    }

    private static AuthenticationScheme Describe(string id, ApiSecurityScheme? scheme)
    {
        var kind = scheme?.Type?.ToLowerInvariant() switch
        {
            "http" when string.Equals(scheme.Scheme, "bearer", StringComparison.OrdinalIgnoreCase) => ApiCredentialKind.Bearer,
            "http" when string.Equals(scheme.Scheme, "basic", StringComparison.OrdinalIgnoreCase) => ApiCredentialKind.Basic,
            "apikey" when scheme.Location == ApiParameterLocation.Header => ApiCredentialKind.ApiKeyHeader,
            "apikey" when scheme.Location == ApiParameterLocation.Query => ApiCredentialKind.ApiKeyQuery,
            "apikey" when scheme.Location == ApiParameterLocation.Cookie => ApiCredentialKind.ApiKeyCookie,
            "oauth2" => ApiCredentialKind.OAuth2,
            "openidconnect" => ApiCredentialKind.OpenIdConnect,
            _ => ApiCredentialKind.Unsupported
        };
        var problem = kind switch
        {
            _ when scheme is null => $"Define the referenced security scheme '{id}'.",
            _ when id != SafeMetadata(id) || scheme!.Name is { } key && key != SafeMetadata(key) =>
                "A security scheme has an unsafe identifier or wire name.",
            ApiCredentialKind.Unsupported => $"Security scheme '{id}' is unsupported by the credential provider. Use an application handler for a custom scheme.",
            ApiCredentialKind.ApiKeyHeader when scheme!.Name is not { } name || !HttpHeaderRules.IsToken(name) ||
                HttpHeaderRules.IsIgnored(name) || HttpHeaderRules.IsRestricted(name) || HttpHeaderRules.IsContent(name) =>
                $"Security scheme '{id}' requires a safe custom request header name.",
            ApiCredentialKind.ApiKeyCookie when scheme!.Name is not { } name || !HttpHeaderRules.IsToken(name) =>
                $"Security scheme '{id}' requires a valid cookie name.",
            ApiCredentialKind.ApiKeyQuery when string.IsNullOrWhiteSpace(scheme!.Name) || scheme.Name.Any(char.IsControl) =>
                $"Security scheme '{id}' requires a valid query parameter name.",
            ApiCredentialKind.OAuth2 when scheme!.Flows.Count == 0 ||
                scheme.Flows.Any(flow =>
                    (flow.Kind is "authorizationCode" or "implicit" && flow.AuthorizationUrl is null) ||
                    (flow.Kind != "implicit" && flow.TokenUrl is null)) =>
                $"Security scheme '{id}' requires OAuth flows with their authorization or token URLs.",
            ApiCredentialKind.OpenIdConnect when scheme!.OpenIdConnectUrl is null =>
                $"Security scheme '{id}' requires an OpenID Connect discovery URL.",
            _ => null
        };

        return new(SafeMetadata(id), kind, scheme?.Type, Clean(scheme?.Scheme), Clean(scheme?.Name), scheme?.Location,
            Clean(scheme?.BearerFormat), scheme?.OpenIdConnectUrl,
            scheme?.Flows.Select(flow => flow with { Scopes = flow.Scopes.Select(SafeMetadata).ToArray() }).ToArray() ?? [],
            problem is null ? null : OpenApiDiagnosticRedactor.Redact(problem));
    }

    private static string? Clean(string? text) => text is null ? null : SafeMetadata(text);

    private static string SafeMetadata(string text) =>
        OpenApiDiagnosticRedactor.Redact(string.Concat(text.Select(character => char.IsControl(character) ? ' ' : character)));
}
