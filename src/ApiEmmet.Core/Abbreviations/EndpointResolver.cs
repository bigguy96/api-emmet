using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.Core.Abbreviations;

/// <summary>A parsed specification with the alias used in abbreviations.</summary>
public sealed record NamedApiSpecification(string Name, OpenApiSpecification Specification);

public sealed record EndpointMatch(NamedApiSpecification Api, ApiOperation Operation);

public enum EndpointResolutionErrorCode { ApiNotFound, EndpointNotFound, AmbiguousEndpoint }

public sealed record EndpointResolutionError(EndpointResolutionErrorCode Code, string Message);

public sealed record EndpointResolutionResult(
    EndpointMatch? Match,
    EndpointResolutionError? Error,
    IReadOnlyList<EndpointMatch> Candidates);

public sealed record EndpointSuggestion(EndpointMatch Endpoint, EndpointSelector Selector);

/// <summary>Indexes parsed documents for exact resolution and partial suggestions.</summary>
public sealed class EndpointResolver
{
    private static readonly StringComparer IgnoreCase = StringComparer.OrdinalIgnoreCase;
    private readonly HashSet<string> _apiNames = new(IgnoreCase);
    private readonly EndpointMatch[] _endpoints;
    private readonly ILookup<string, EndpointMatch> _byOperationId;
    private readonly ILookup<string, EndpointMatch> _byPath;

    public EndpointResolver(IEnumerable<NamedApiSpecification> apis)
    {
        ArgumentNullException.ThrowIfNull(apis);
        List<EndpointMatch> endpoints = [];
        foreach (var api in apis)
        {
            ArgumentNullException.ThrowIfNull(api);
            ArgumentException.ThrowIfNullOrWhiteSpace(api.Name);
            ArgumentNullException.ThrowIfNull(api.Specification);
            if (!IsValidAlias(api.Name))
            {
                throw new ArgumentException($"API alias '{api.Name}' cannot contain colons, whitespace, or control characters.", nameof(apis));
            }

            if (!_apiNames.Add(api.Name))
            {
                throw new ArgumentException($"API alias '{api.Name}' is already registered.", nameof(apis));
            }

            endpoints.AddRange(api.Specification.Operations.Select(operation => new EndpointMatch(api, operation)));
        }

        _endpoints = endpoints.OrderBy(endpoint => endpoint.Api.Name, IgnoreCase)
            .ThenBy(endpoint => endpoint.Operation.Method.Method, IgnoreCase)
            .ThenBy(endpoint => endpoint.Operation.Path, IgnoreCase)
            .ThenBy(endpoint => endpoint.Operation.Path, StringComparer.Ordinal)
            .ThenBy(endpoint => endpoint.Operation.OperationId, StringComparer.Ordinal)
            .ToArray();
        _byOperationId = _endpoints.Where(endpoint => HasOperationId(endpoint.Operation))
            .ToLookup(endpoint => endpoint.Operation.OperationId!, IgnoreCase);
        _byPath = _endpoints.ToLookup(endpoint => endpoint.Operation.Path, IgnoreCase);
    }

    public static bool IsValidAlias(string? alias) => !string.IsNullOrEmpty(alias) &&
        !alias.Any(character => character == ':' || char.IsWhiteSpace(character) || char.IsControl(character));

    public EndpointResolutionResult Resolve(GenerationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Method);
        ArgumentNullException.ThrowIfNull(request.Endpoint);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Endpoint.Value);

        if (request.ApiName is { } apiName && !_apiNames.Contains(apiName))
        {
            return new(null, new(EndpointResolutionErrorCode.ApiNotFound, $"API '{apiName}' is not registered."), []);
        }

        var lookup = request.Endpoint switch
        {
            EndpointSelector.OperationId => _byOperationId,
            EndpointSelector.Route => _byPath,
            _ => throw new ArgumentException("Unsupported endpoint selector.", nameof(request))
        };
        var matches = lookup[request.Endpoint.Value]
            .Where(endpoint => MatchesScope(endpoint, request.Method, request.ApiName))
            .ToArray();
        var selection = $"{request.Method} '{request.Endpoint.Value}'";
        return matches.Length switch
        {
            0 => new(null, new(EndpointResolutionErrorCode.EndpointNotFound,
                $"No endpoint matches {selection}{(request.ApiName is null ? "" : $" in API '{request.ApiName}'")}. " +
                "Check the HTTP method and operation ID, or select an exact OpenAPI path."), []),
            1 => new(matches[0], null, []),
            _ => new(null, new(EndpointResolutionErrorCode.AmbiguousEndpoint,
                $"{matches.Length} endpoints match {selection}. Use an API alias or exact OpenAPI path to narrow the match."),
                matches)
        };
    }

    /// <summary>Returns exact matches first, followed by prefix and substring matches.</summary>
    public IReadOnlyList<EndpointSuggestion> Suggest(
        string? partial = null, HttpMethod? method = null, string? apiName = null, int limit = 20)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(limit);
        var text = partial?.Trim() ?? "";
        return _endpoints.Where(endpoint => MatchesScope(endpoint, method, apiName))
            .Select(endpoint => (Endpoint: endpoint, Rank: Math.Min(
                MatchRank(endpoint.Operation.OperationId, text), MatchRank(endpoint.Operation.Path, text))))
            .Where(match => match.Rank < int.MaxValue)
            .OrderBy(match => match.Rank)
            .Take(limit)
            .Select(match => new EndpointSuggestion(match.Endpoint, SuggestedSelector(match.Endpoint)))
            .ToArray();
    }

    private EndpointSelector SuggestedSelector(EndpointMatch endpoint)
    {
        var operation = endpoint.Operation;
        if (HasOperationId(operation) && !operation.OperationId!.StartsWith('/') &&
            _byOperationId[operation.OperationId].Count(match =>
                MatchesScope(match, operation.Method, endpoint.Api.Name)) == 1)
        {
            return new EndpointSelector.OperationId(operation.OperationId);
        }

        return new EndpointSelector.Route(operation.Path);
    }

    private static bool MatchesScope(EndpointMatch endpoint, HttpMethod? method, string? apiName) =>
        (method is null || method.Equals(endpoint.Operation.Method)) &&
        (apiName is null || IgnoreCase.Equals(apiName, endpoint.Api.Name));

    private static bool HasOperationId(ApiOperation operation) => !string.IsNullOrWhiteSpace(operation.OperationId);

    private static int MatchRank(string? value, string partial)
    {
        if (partial.Length == 0 || IgnoreCase.Equals(value, partial))
        {
            return 0;
        }

        if (value?.StartsWith(partial, StringComparison.OrdinalIgnoreCase) == true)
        {
            return 1;
        }

        return value?.Contains(partial, StringComparison.OrdinalIgnoreCase) == true ? 2 : int.MaxValue;
    }
}
