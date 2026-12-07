using System.Diagnostics.CodeAnalysis;

namespace ApiEmmet.Core.Abbreviations;

public enum AbbreviationErrorCode
{
    EmptyInput,
    InvalidPrefix,
    InvalidSegmentCount,
    MissingSegment,
    InvalidSegment,
    UnsupportedMethod
}

public sealed record AbbreviationError(AbbreviationErrorCode Code, string Message, int? SegmentIndex = null);

public sealed record AbbreviationParseResult(GenerationRequest? Request, AbbreviationError? Error);

/// <summary>
/// Parses api:method:operationId, api:method:operationId:template, and
/// api:apiName:method:operationId:template. A selector beginning with '/' is
/// interpreted as an exact OpenAPI path template.
/// </summary>
public sealed class AbbreviationParser
{
    private static readonly HttpMethod[] DefaultMethods =
    [
        HttpMethod.Get, HttpMethod.Head, HttpMethod.Post, HttpMethod.Put, HttpMethod.Patch,
        HttpMethod.Delete, HttpMethod.Options, HttpMethod.Trace, HttpMethod.Connect, new("QUERY")
    ];

    private readonly Dictionary<string, HttpMethod> _methods =
        DefaultMethods.ToDictionary(method => method.Method, StringComparer.OrdinalIgnoreCase);

    public AbbreviationParser(IEnumerable<HttpMethod>? additionalMethods = null)
    {
        foreach (var method in additionalMethods ?? [])
        {
            _methods.TryAdd(method.Method, new HttpMethod(method.Method.ToUpperInvariant()));
        }
    }

    public AbbreviationParseResult Parse(string? abbreviation)
    {
        if (string.IsNullOrWhiteSpace(abbreviation))
        {
            return Fail(AbbreviationErrorCode.EmptyInput, "Enter an abbreviation such as 'api:GET:GetLocation'.");
        }

        var segments = abbreviation.Trim().Split(':');
        if (!segments[0].Equals("api", StringComparison.OrdinalIgnoreCase))
        {
            return Fail(AbbreviationErrorCode.InvalidPrefix, "The abbreviation must begin with 'api:'.", 0);
        }

        if (segments.Length is < 3 or > 5)
        {
            return Fail(AbbreviationErrorCode.InvalidSegmentCount,
                "Use 'api:method:operationId', optionally followed by ':template'. To select an API, use 'api:apiName:method:operationId:template'.");
        }

        var fields = segments.Length == 5
            ? new[] { "prefix", "API name", "HTTP method", "operation ID or route", "template" }
            : new[] { "prefix", "HTTP method", "operation ID or route", "template" };

        for (var index = 1; index < segments.Length; index++)
        {
            var segment = segments[index];
            if (segment.Length == 0)
            {
                return Fail(AbbreviationErrorCode.MissingSegment, $"The {fields[index]} is missing.", index);
            }

            if (segment.Any(character => char.IsWhiteSpace(character) || char.IsControl(character)))
            {
                return Fail(AbbreviationErrorCode.InvalidSegment,
                    $"The {fields[index]} cannot contain whitespace or control characters.", index);
            }
        }

        var named = segments.Length == 5;
        var methodIndex = named ? 2 : 1;
        var method = segments[methodIndex];
        if (!TryParseMethod(method, out var parsedMethod))
        {
            return Fail(AbbreviationErrorCode.UnsupportedMethod, $"HTTP method '{method}' is unsupported.", methodIndex);
        }

        var endpoint = segments[methodIndex + 1];
        EndpointSelector selector = endpoint.StartsWith('/')
            ? new EndpointSelector.Route(endpoint)
            : new EndpointSelector.OperationId(endpoint);
        return new(new GenerationRequest(parsedMethod, selector,
            named ? segments[1] : null, segments.Length >= 4 ? segments[^1] : null), null);
    }

    public bool TryParseMethod(string method, [NotNullWhen(true)] out HttpMethod? parsedMethod) =>
        _methods.TryGetValue(method, out parsedMethod);

    private static AbbreviationParseResult Fail(AbbreviationErrorCode code, string message, int? segmentIndex = null)
        => new(null, new AbbreviationError(code, message, segmentIndex));
}
