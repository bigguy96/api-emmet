using System.Text.Json;
using System.Text.RegularExpressions;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.Core.Generation;

internal sealed class CSharpProjection(OpenApiSpecification specification, CSharpTypeMapper? types = null)
{
    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class",
        "const", "continue", "decimal", "default", "delegate", "do", "double", "else", "enum", "event",
        "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto", "if",
        "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace", "new",
        "null", "object", "operator", "out", "override", "params", "private", "protected", "public",
        "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string",
        "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe",
        "ushort", "using", "virtual", "void", "volatile", "while", "await"
    };

    private readonly CSharpTypeMapper _types = types ?? new(specification.Schemas);
    private readonly CSharpTypeMapper _parameterTypes = new(specification.Schemas);

    internal static bool IsKeyword(string value) => Keywords.Contains(value);

    public CSharpTemplateContext Create(ApiOperation operation, CSharpGenerationOptions options, bool includeMethodName)
    {
        var method = operation.Method.Method.ToUpperInvariant() switch
        {
            "GET" => "Get",
            "POST" => "Post",
            "PUT" => "Put",
            "PATCH" => "Patch",
            "DELETE" => "Delete",
            _ => throw new NotSupportedException($"HTTP method '{operation.Method}' is unsupported by the C# templates.")
        };

        var names = new HashSet<string>(StringComparer.Ordinal)
        {
            "httpClient", "request", "response", "requestPath", "queryParameters", "queryValue", "segment",
            "body", "result", "cancellationToken", "authenticate", "EncodeApiParameter", "apiBaseAddress",
            "apiClient", "apiCredential", "apiCredentialQuery", "apiCredentialCookies", "apiAuthPath",
            "AddApiHeader", "FormatApiHeaderValue", "FormatApiHeaderPart", "FormatApiHeaderObject",
            "SendApiRequest", "ReadApiResponse", "FetchApiCredential", "nameof",
            "downloadDestination", "apiTransferResponse", "apiTransferForm", "apiTransferValues", "apiPart",
            "FormatApiFormValue", "JoinApiFormValues", "AddApiFilePart", "ReadApiDownloadMetadata", "apiDownloadMetadata",
            "apiDownloadStream", "apiResponseType"
        };
        // C# 7.3 disallows shadowing outer parameters even inside local functions.
        if (options.Selection?.Profile == GenerationProfiles.Legacy)
        {
            names.UnionWith(["value", "text", "flag", "date", "client", "message", "token", "exception", "error",
                "scheme", "scopes", "credential", "headers", "name", "character", "httpDate", "bytes", "span",
                "f", "d", "equalsIsDelimiter", "part", "fields", "explode", "field", "values", "form", "file",
                "declaredMedia", "allowOverride", "media", "chosen", "candidate", "jsonPart"]);
        }
        var authentication = CreateAuthentication(operation, options, names);
        var required = new List<CSharpMethodArgument>
        {
            authentication.UsesCredentialProvider
                ? new("global::System.Uri", "apiBaseAddress") : new("global::System.Net.Http.HttpClient", "httpClient")
        };
        var optional = new List<CSharpMethodArgument>();
        var pathArguments = new Dictionary<string, string>(StringComparer.Ordinal);
        var query = new List<CSharpQueryParameter>();
        var headers = new List<CSharpHeaderParameter>();
        var headerNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var headerProjection = new CSharpHeaderProjection(specification.Schemas);

        foreach (var parameter in operation.Parameters)
        {
            if (parameter.Location == ApiParameterLocation.Header)
            {
                if (HttpHeaderRules.IsIgnored(parameter.Name) || (!parameter.Required && !options.IncludeOptionalHeaders))
                {
                    continue;
                }

                if (!headerNames.Add(parameter.Name))
                {
                    throw new NotSupportedException($"Duplicate header parameter '{parameter.Name}'.");
                }

                var header = headerProjection.Create(parameter, UniqueParameterName(parameter.Name, names),
                    operation.RequestBody is not null);
                headers.Add(header);
                (parameter.Required ? required : optional)
                    .Add(new(header.Type, header.Name, header.Optional ? header.DefaultValue ?? "null" : null));
                continue;
            }

            var type = _parameterTypes.Map(parameter.Schema);
            var name = UniqueParameterName(parameter.Name, names);
            if (parameter.Location is not (ApiParameterLocation.Path or ApiParameterLocation.Query) ||
                parameter.Content.Count != 0 || !(type.IsScalar || type.Item is { IsScalar: true }))
            {
                throw new NotSupportedException($"The C# templates cannot serialize {parameter.Location} parameter '{parameter.Name}'.");
            }

            var declaration = type.Declaration;
            if (parameter.Location == ApiParameterLocation.Path)
            {
                if (!parameter.Required || type.IsNullable || !StyleMatches(parameter.Style, "simple"))
                {
                    throw new NotSupportedException($"Path parameter '{parameter.Name}' must be required, non-null, and use simple serialization.");
                }

                if (!pathArguments.TryAdd(parameter.Name, type.Item is null
                    ? $"EncodeApiParameter({name})"
                    : $"string.Join(\",\", global::System.Linq.Enumerable.Select({name}, queryValue => EncodeApiParameter(queryValue)))"))
                {
                    throw new NotSupportedException($"Duplicate path parameter '{parameter.Name}'.");
                }
            }
            else
            {
                if (!StyleMatches(parameter.Style, "form") || parameter.AllowReserved)
                {
                    throw new NotSupportedException($"Query parameter '{parameter.Name}' must use form serialization with reserved characters encoded.");
                }

                query.Add(new(name, Literal(Uri.EscapeDataString(parameter.Name)), !parameter.Required,
                    type.Item is not null, parameter.Explode));
            }

            if (parameter.Required)
            {
                required.Add(new(declaration, name));
            }
            else
            {
                optional.Add(new(AsNullable(declaration), name, "null"));
            }
        }

        ValidateTransferOptions(options);
        var mediaTypes = new MediaTypeResolver(specification.Schemas);
        var selected = mediaTypes.Request(operation.RequestBody, options.RequestMediaType);
        var projectedResponses = mediaTypes.Responses(operation.Responses, options.ResponseMediaType);
        var response = CreateResponse(projectedResponses, options);
        if (response.Kind == "binary" && !response.ReturnsOwned)
        {
            required.Add(new("global::System.IO.Stream", "downloadDestination"));
        }

        CSharpJsonBody? body = null;
        CSharpTransferBody? transferBody = null;
        if (selected is { Kind: ApiMediaKind.Json })
        {
            var type = _types.Map(selected.Media.Schema).Declaration;
            var isOptional = !operation.RequestBody!.Required;
            body = new(Literal(selected.Media.ContentType), isOptional);
            AddBodyArgument(type, isOptional, "body");
        }
        else if (selected is not null)
        {
            var isOptional = !operation.RequestBody!.Required;
            List<CSharpFormField> fields = [];
            if (selected.Kind is ApiMediaKind.Binary or ApiMediaKind.Text)
            {
                AddBodyArgument(selected.Kind == ApiMediaKind.Binary ? "global::System.IO.Stream" : "string", isOptional, "body");
            }
            else
            {
                foreach (var field in mediaTypes.Fields(selected.Media, selected.Kind))
                {
                    var name = UniqueParameterName(field.Name, names);
                    var type = field.Kind == "file"
                        ? $"global::{options.TransferNamespace}.ApiEmmetTransfer.{options.FileInputName}"
                        : _types.Map(field.Schema).Declaration;
                    if (field.Multiple && field.Kind == "file")
                    {
                        type = $"global::System.Collections.Generic.IReadOnlyList<{type}>";
                    }

                    var omit = isOptional || !field.Required;
                    AddBodyArgument(type, omit, name);
                    fields.Add(new(name, Literal(field.Name), field.Kind, field.Required, omit, field.Multiple, field.Explode,
                        field.ContentType is { } media ? Literal(media) : null,
                        field.Kind == "file" && !selected.Media.Encoding.ContainsKey(field.Name) &&
                        field.ContentType == "application/octet-stream"));
                }
            }

            transferBody = new(selected.Kind.ToString().ToLowerInvariant(), Literal(selected.Media.ContentType), isOptional,
                options.StreamOwnership == TransferStreamOwnership.Transfer, fields);
        }

        if (authentication.UseCallback)
        {
            const string callback = "global::System.Func<global::System.Net.Http.HttpRequestMessage, " +
                "global::System.Threading.CancellationToken, global::System.Threading.Tasks.ValueTask>";
            if (authentication.Required)
            {
                required.Add(new(callback, "authenticate"));
            }
            else
            {
                optional.Add(new($"{callback}?", "authenticate", "null"));
            }
        }
        else if (authentication.ProviderName is { } provider)
        {
            const string providerType = "global::System.Func<global::System.Uri, string, " +
                "global::System.Collections.Generic.IReadOnlyList<string>, global::System.Threading.CancellationToken, " +
                "global::System.Threading.Tasks.ValueTask<(string? Value, string? Password)>>";
            required.Add(new(providerType, provider));
        }

        return new(includeMethodName ? GetMethodName(operation) : "", method,
            PathExpression(operation.Path, pathArguments), pathArguments.Count > 0, query,
            [.. required, .. optional, new("global::System.Threading.CancellationToken", "cancellationToken", "default")],
            body, response, authentication)
        {
            UsesGeneratedDtos = types is not null,
            HeaderParameters = headers,
            TransferBody = transferBody,
            TransferNamespace = options.TransferNamespace,
            FileInputName = options.FileInputName,
            BinaryMediaLiterals = MediaTypeResolver.BinaryMediaTypes.Select(Literal).ToArray(),
            ValidateResponseMedia = response.IsTransfer || options.ResponseMediaType is not null ||
                operation.Responses.Where(item => MediaTypeResolver.IsSuccess(item.StatusCode))
                    .SelectMany(item => item.Content).Any(item => mediaTypes.Describe(item, request: false).Kind != ApiMediaKind.Json)
        };

        void AddBodyArgument(string type, bool isOptional, string name) =>
            (isOptional ? optional : required).Add(new(isOptional ? AsNullable(type) : type, name, isOptional ? "null" : null));
    }

    private string GetMethodName(ApiOperation operation)
    {
        var requested = Identity(operation);
        var groups = specification.Operations.Select(Identity).Append(requested).Distinct()
            .OrderBy(item => item.Method, StringComparer.Ordinal)
            .ThenBy(item => item.Path, StringComparer.Ordinal)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .ToLookup(BaseName, StringComparer.Ordinal);
        var original = BaseName(requested);
        if (groups[original].Count() == 1)
        {
            return original;
        }

        // Reserve every natural name first. A generated suffix must not take another operation's name.
        var reserved = groups.Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var group in groups.OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            var suffix = 2;
            foreach (var (identity, index) in group.Select((value, index) => (value, index)))
            {
                var name = group.Key;
                if (index > 0)
                {
                    do
                    {
                        name = FormattableString.Invariant($"{group.Key[..^5]}{suffix++}Async");
                    } while (!reserved.Add(name));
                }

                if (identity == requested)
                {
                    return name;
                }
            }
        }

        return original;

        static (string Method, string Path, string? Id) Identity(ApiOperation item) =>
            (item.Method.Method.ToUpperInvariant(), item.Path, item.OperationId);

        static string BaseName((string Method, string Path, string? Id) item)
        {
            // Keep the original casing of fallback names for operations without an ID.
            var method = char.ToUpperInvariant(item.Method[0]) + item.Method[1..].ToLowerInvariant();
            var name = CSharpNames.Identifier(item.Id ?? $"{method} {item.Path}", "SendRequest");
            return name.EndsWith("Async", StringComparison.Ordinal) ? name : $"{name}Async";
        }
    }

    private CSharpResponse CreateResponse(IReadOnlyList<SelectedResponse> responses, CSharpGenerationOptions options)
    {
        var emptyStatuses = new List<string>();
        var bodyStatuses = new List<string>();
        var mediaTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        CSharpType? jsonType = null;
        var kind = ApiMediaKind.Json;
        foreach (var response in responses)
        {
            var status = response.Response.StatusCode.ToUpperInvariant();
            if (response.Content.Count == 0)
            {
                emptyStatuses.Add(status);
                continue;
            }

            kind = response.Content[0].Kind;
            bodyStatuses.Add(status);
            mediaTypes.UnionWith(response.Content.Select(item => item.Media.ContentType));
            if (kind != ApiMediaKind.Json)
            {
                continue;
            }

            var type = _types.Map(response.Content[0].Media.Schema);
            if (jsonType is not null && !StringComparer.Ordinal.Equals(jsonType.Name, type.Name))
            {
                throw new NotSupportedException("Successful responses use different C# types.");
            }

            jsonType = type with { IsNullable = type.IsNullable || jsonType?.IsNullable == true };
        }

        if (mediaTypes.Count == 0)
        {
            return new(null, null, false, null, []);
        }

        var emptyCondition = emptyStatuses.Contains("2XX", StringComparer.Ordinal)
            ? $"(int)response.StatusCode is not ({string.Join(" or ", bodyStatuses)})"
            : emptyStatuses.Count == 0 ? null : $"(int)response.StatusCode is {string.Join(" or ", emptyStatuses)}";
        var owned = kind == ApiMediaKind.Binary && options.DownloadStrategy == DownloadStrategy.Owned;
        var bodyType = kind switch
        {
            ApiMediaKind.Binary when owned => $"global::{options.TransferNamespace}.ApiEmmetTransfer.ApiEmmetDownload",
            ApiMediaKind.Binary when options.IncludeDownloadMetadata => "(string? MediaType, long? ContentLength, string? FileName)",
            ApiMediaKind.Binary => null,
            ApiMediaKind.Text => "string",
            _ => jsonType!.Declaration
        };
        return new(bodyType is null || emptyCondition is null ? bodyType : AsNullable(bodyType),
            jsonType?.Declaration, jsonType is { IsReference: true, IsNullable: false }, emptyCondition,
            mediaTypes.Order(StringComparer.OrdinalIgnoreCase).Select(Literal).ToArray())
        {
            Kind = kind.ToString().ToLowerInvariant(),
            ReturnsOwned = owned,
            IncludesMetadata = kind == ApiMediaKind.Binary && options.IncludeDownloadMetadata,
            MediaNameLiterals = mediaTypes.Select(media => MediaTypeResolver.Parse(media).MediaType!.ToLowerInvariant())
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(Literal).ToArray()
        };
    }

    private static void ValidateTransferOptions(CSharpGenerationOptions options)
    {
        if (!Enum.IsDefined(options.StreamOwnership) || !Enum.IsDefined(options.DownloadStrategy) ||
            options.FileInputName is not { Length: > 0 and <= 64 } name ||
            !(char.IsAsciiLetter(name[0]) || name[0] == '_') ||
            name.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '_') || IsKeyword(name) ||
            name is "ApiEmmetDownload" or "ApiEmmetUploadStream" or "ApiEmmetTransfer" or "Stream" or "FileName" or "ContentType")
        {
            throw new NotSupportedException("Choose supported transfer options and a valid unused C# file input type name.");
        }
    }

    private CSharpAuthentication CreateAuthentication(ApiOperation operation, CSharpGenerationOptions options,
        HashSet<string> names)
    {
        if (!Enum.IsDefined(options.Authentication))
        {
            throw new NotSupportedException("Select a supported authentication strategy.");
        }

        if (options.AuthenticationAlternative is not null && options.Authentication != CSharpAuthenticationMode.CredentialProvider)
        {
            throw new NotSupportedException("An authentication alternative can be selected with the credential provider strategy.");
        }

        var alternatives = operation.Security.Select(alternative => (IReadOnlyList<CSharpAuthenticationRequirement>)
            alternative.Requirements.Select(item => new CSharpAuthenticationRequirement(item.SchemeId, item.Scopes)).ToArray())
            .ToArray();
        var hasSchemes = alternatives.Any(alternative => alternative.Count > 0);
        var required = hasSchemes && alternatives.All(alternative => alternative.Count > 0);
        var legacy = new CSharpAuthentication(hasSchemes && options.Authentication == CSharpAuthenticationMode.RequestCallback,
            required, alternatives);
        if (options.Authentication != CSharpAuthenticationMode.CredentialProvider)
        {
            return legacy;
        }

        var choices = AuthenticationResolver.Resolve(specification, operation, options.IncludeOptionalHeaders);
        if (choices.Count == 0 && options.AuthenticationAlternative is null)
        {
            return legacy;
        }

        if (choices.Count > 1 && options.AuthenticationAlternative is null)
        {
            throw new NotSupportedException("Select a zero-based authentication alternative from endpoint inspection.");
        }

        var selected = options.AuthenticationAlternative ?? 0;
        if (selected < 0 || selected >= choices.Count)
        {
            throw new NotSupportedException("The authentication alternative is outside the operation's declared range.");
        }

        var choice = choices[selected];
        if (!choice.ProviderSupported)
        {
            throw new NotSupportedException(string.Join(" ", choice.ProviderDiagnostics));
        }

        if (choice.Anonymous)
        {
            return legacy with { Required = false };
        }

        var provider = options.CredentialProviderName;
        if (provider is not { Length: > 0 and <= 64 } ||
            !(char.IsAsciiLetter(provider[0]) || provider[0] == '_') ||
            provider.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '_') ||
            IsKeyword(provider) || provider is "credential" or "scheme" or "scopes" || !names.Add(provider))
        {
            throw new NotSupportedException("Choose an unused ASCII C# identifier for the credential provider.");
        }

        return legacy with
        {
            ProviderName = provider,
            Required = true,
            Credentials = choice.Requirements.Select(item => new CSharpCredentialRequirement(item.Scheme.Kind.ToString(),
                Literal(item.Scheme.Id), item.Scheme.Name is { } name
                    ? Literal(item.Scheme.Kind == ApiCredentialKind.ApiKeyQuery ? Uri.EscapeDataString(name) : name) : null,
                "[" + string.Join(", ", item.Scopes.Select(Literal)) + "]")).ToArray()
        };
    }

    private static string PathExpression(string path, IReadOnlyDictionary<string, string> arguments)
    {
        if (!path.StartsWith('/') || path.StartsWith("//", StringComparison.Ordinal) ||
            path.IndexOfAny(['?', '#', '\\']) >= 0 || path.Any(char.IsControl) ||
            path.Split('/').Any(segment => Uri.UnescapeDataString(segment) is "." or ".."))
        {
            throw new NotSupportedException($"'{path}' is not a supported relative OpenAPI path.");
        }

        List<string> parts = [];
        var used = new HashSet<string>(StringComparer.Ordinal);
        var start = 1;
        foreach (Match match in ApiPathTemplate.Placeholder().Matches(path))
        {
            AppendLiteral(path[start..match.Index]);
            var name = match.Groups[1].Value;
            if (!arguments.TryGetValue(name, out var value))
            {
                throw new NotSupportedException($"Path placeholder '{{{name}}}' has no matching parameter.");
            }

            parts.Add(value);
            used.Add(name);
            start = match.Index + match.Length;
        }

        AppendLiteral(path[start..]);
        if (used.Count != arguments.Count)
        {
            throw new NotSupportedException("The operation declares path parameters absent from its route.");
        }

        return parts.Count == 0 ? Literal("") : string.Join(" + ", parts);

        void AppendLiteral(string value)
        {
            if (value.Contains('{') || value.Contains('}'))
            {
                throw new NotSupportedException($"Path '{path}' contains an invalid placeholder.");
            }

            if (value.Length != 0)
            {
                parts.Add(Literal(value));
            }
        }
    }

    private static string UniqueParameterName(string wireName, HashSet<string> names)
    {
        var root = CSharpNames.Identifier(wireName, "parameter", camelCase: true);
        var name = root;
        for (var suffix = 2; !names.Add(name); suffix++)
        {
            name = FormattableString.Invariant($"{root}{suffix}");
        }

        return Keywords.Contains(name) ? $"@{name}" : name;
    }

    private static bool StyleMatches(string? style, string expected) =>
        style is null || style.Equals(expected, StringComparison.OrdinalIgnoreCase);

    private static string AsNullable(string type) => type.EndsWith('?') ? type : $"{type}?";

    private static string Literal(string value) => JsonSerializer.Serialize(value);

}
