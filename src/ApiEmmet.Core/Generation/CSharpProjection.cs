using System.Net.Http.Headers;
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
            "body", "result", "cancellationToken", "authenticate", "EncodeApiParameter"
        };
        var required = new List<CSharpMethodArgument> { new("global::System.Net.Http.HttpClient", "httpClient") };
        var optional = new List<CSharpMethodArgument>();
        var pathArguments = new Dictionary<string, string>(StringComparer.Ordinal);
        var query = new List<CSharpQueryParameter>();

        foreach (var parameter in operation.Parameters)
        {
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

        CSharpJsonBody? body = null;
        if (operation.RequestBody is { } requestBody)
        {
            var media = JsonContent(requestBody.Content) ??
                throw new NotSupportedException("The request body has no concrete JSON media type.");
            var type = _types.Map(media.Schema).Declaration;
            body = new(Literal(media.ContentType), !requestBody.Required);
            if (requestBody.Required)
            {
                required.Add(new(type, "body"));
            }
            else
            {
                optional.Add(new(AsNullable(type), "body", "null"));
            }
        }

        var authentication = CreateAuthentication(operation, options);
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

        return new(includeMethodName ? GetMethodName(operation) : "", method,
            PathExpression(operation.Path, pathArguments), pathArguments.Count > 0, query,
            [.. required, .. optional, new("global::System.Threading.CancellationToken", "cancellationToken", "default")],
            body, CreateResponse(operation.Responses), authentication)
        {
            UsesGeneratedDtos = types is not null
        };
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

    private CSharpResponse CreateResponse(IReadOnlyList<ApiResponse> responses)
    {
        var success = responses.Where(response => IsSuccess(response.StatusCode)).ToArray();
        if (success.Length == 0)
        {
            throw new NotSupportedException("No successful (2xx) response is declared.");
        }

        var emptyStatuses = new List<string>();
        var jsonStatuses = new List<string>();
        var mediaTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        CSharpType? jsonType = null;
        foreach (var response in success)
        {
            var status = response.StatusCode.ToUpperInvariant();
            if (status is "204" or "205" || response.Content.Count == 0)
            {
                emptyStatuses.Add(status);
                continue;
            }

            var media = JsonContent(response.Content) ??
                throw new NotSupportedException($"Successful response '{status}' has no concrete JSON media type.");
            var type = _types.Map(media.Schema);
            if (jsonType is not null && !StringComparer.Ordinal.Equals(jsonType.Name, type.Name))
            {
                throw new NotSupportedException("Successful responses use different C# types.");
            }

            jsonType = type with { IsNullable = type.IsNullable || jsonType?.IsNullable == true };
            jsonStatuses.Add(status);
            mediaTypes.Add(media.ContentType);
        }

        if (jsonType is null)
        {
            return new(null, null, false, null, []);
        }

        var emptyCondition = emptyStatuses.Contains("2XX", StringComparer.Ordinal)
            ? $"(int)response.StatusCode is not ({string.Join(" or ", jsonStatuses)})"
            : emptyStatuses.Count == 0 ? null : $"(int)response.StatusCode is {string.Join(" or ", emptyStatuses)}";
        return new(emptyCondition is null ? jsonType.Declaration : AsNullable(jsonType.Declaration),
            jsonType.Declaration, jsonType.IsReference && !jsonType.IsNullable, emptyCondition,
            mediaTypes.Order(StringComparer.OrdinalIgnoreCase).Select(Literal).ToArray());
    }

    private static CSharpAuthentication CreateAuthentication(ApiOperation operation, CSharpGenerationOptions options)
    {
        if (options.Authentication is not (CSharpAuthenticationMode.RequestCallback or CSharpAuthenticationMode.HttpClientHandler))
        {
            throw new NotSupportedException($"Authentication mode '{options.Authentication}' is unsupported.");
        }

        var alternatives = operation.Security.Select(alternative => (IReadOnlyList<CSharpAuthenticationRequirement>)
            alternative.Requirements.Select(item => new CSharpAuthenticationRequirement(item.SchemeId, item.Scopes)).ToArray())
            .ToArray();
        var hasSchemes = alternatives.Any(alternative => alternative.Count > 0);
        var required = hasSchemes && alternatives.All(alternative => alternative.Count > 0);
        return new(hasSchemes && options.Authentication == CSharpAuthenticationMode.RequestCallback, required, alternatives);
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

    internal static ApiMediaType? JsonContent(IReadOnlyList<ApiMediaType> mediaTypes)
    {
        ApiMediaType? vendorJson = null;
        ApiMediaType? textJson = null;
        foreach (var media in mediaTypes)
        {
            if (!MediaTypeHeaderValue.TryParse(media.ContentType, out var header) ||
                header.MediaType is not { } type || type.Contains('*'))
            {
                continue;
            }

            if (type.Equals("application/json", StringComparison.OrdinalIgnoreCase))
            {
                return media;
            }

            if (type.EndsWith("+json", StringComparison.OrdinalIgnoreCase))
            {
                vendorJson ??= media;
            }
            else if (type.Equals("text/json", StringComparison.OrdinalIgnoreCase))
            {
                textJson ??= media;
            }
        }

        return vendorJson ?? textJson;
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

    private static bool IsSuccess(string status) => status.Equals("2XX", StringComparison.OrdinalIgnoreCase) ||
        status.Length == 3 && status[0] == '2' && char.IsAsciiDigit(status[1]) && char.IsAsciiDigit(status[2]);

    private static bool StyleMatches(string? style, string expected) =>
        style is null || style.Equals(expected, StringComparison.OrdinalIgnoreCase);

    private static string AsNullable(string type) => type.EndsWith('?') ? type : $"{type}?";

    private static string Literal(string value) => JsonSerializer.Serialize(value);

}
