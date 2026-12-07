using System.Text;
using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.UnitTests;

public sealed class EndpointResolverTests
{
    [Fact]
    public async Task ResolvesOperationIdsAndSharedRoutesInTheParsedSample()
    {
        var fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "SampleApi.openapi.json");
        var parsed = await new OpenApiParser().ParseFileAsync(fixture);
        var specification = Assert.IsType<OpenApiSpecification>(parsed.Specification);
        var resolver = new EndpointResolver([new("Sample", specification)]);

        var byName = resolver.Resolve(Parse("API:sAmPlE:pOsT:createsubscription:CSharp"));
        Assert.Null(byName.Error);
        var match = Assert.IsType<EndpointMatch>(byName.Match);
        Assert.Same(specification, match.Api.Specification);
        Assert.Equal("CreateSubscription", match.Operation.OperationId);
        Assert.Equal("Sample", match.Api.Name);

        var byRoute = resolver.Resolve(Parse("api:delete:/API/SUBSCRIPTIONS/{ID}"));
        Assert.Equal("DeleteSubscription", byRoute.Match!.Operation.OperationId);
        Assert.Equal("GetSubscription", resolver.Resolve(Parse("api:get:/api/subscriptions/{id}")).Match!.Operation.OperationId);
        Assert.Equal("GetSubscriptionSummary", resolver.Resolve(Parse("api:get:/api/subscriptions/summary")).Match!.Operation.OperationId);
        Assert.Equal(EndpointResolutionErrorCode.EndpointNotFound,
            resolver.Resolve(Parse("api:get:/api/subscriptions/1")).Error!.Code);
    }

    [Fact]
    public async Task HandlesMissingAndDuplicateIdsFromParsedDocuments()
    {
        const string json = """
            {
              "openapi": "3.1.0",
              "info": {"title": "Sample", "version": "v1"},
              "paths": {
                "/second": {"get": {"operationId": "Find", "responses": {"200": {"description": "OK"}}}},
                "/without-id": {"get": {"responses": {"200": {"description": "OK"}}}},
                "/first": {
                  "get": {"operationId": "Find", "responses": {"200": {"description": "OK"}}},
                  "post": {"operationId": "Find", "responses": {"200": {"description": "OK"}}}
                }
              }
            }
            """;
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var parsed = await new OpenApiParser().ParseAsync(input);
        Assert.True(parsed.Success, string.Join(Environment.NewLine, parsed.Diagnostics.Select(item => item.Message)));
        var resolver = new EndpointResolver([new("Sample", parsed.Specification!)]);

        var ambiguous = resolver.Resolve(Parse("api:get:find"));
        Assert.Null(ambiguous.Match);
        Assert.Equal(EndpointResolutionErrorCode.AmbiguousEndpoint, ambiguous.Error!.Code);
        Assert.Contains("2 endpoints", ambiguous.Error.Message);
        Assert.Equal(["/first", "/second"], ambiguous.Candidates.Select(candidate => candidate.Operation.Path));

        Assert.Equal("/first", resolver.Resolve(Parse("api:post:fInD")).Match!.Operation.Path);
        var noId = resolver.Resolve(Parse("api:get:/without-id")).Match!;
        Assert.Null(noId.Operation.OperationId);
        Assert.Equal("/without-id", noId.Operation.Path);
        Assert.All(resolver.Suggest("find", HttpMethod.Get),
            suggestion => Assert.IsType<EndpointSelector.Route>(suggestion.Selector));
    }

    [Fact]
    public void RequiresDisambiguationAcrossApisAndPreservesTheirAliases()
    {
        var alpha = Named("Alpha", Operation("GetSubscription", "/subscriptions/{id}"));
        var beta = Named("Beta", Operation("getsubscription", "/subscriptions/{id}"));
        var resolver = new EndpointResolver([beta, alpha]);

        var result = resolver.Resolve(Parse("api:get:GetSubscription:Client"));

        Assert.Equal(EndpointResolutionErrorCode.AmbiguousEndpoint, result.Error!.Code);
        Assert.Null(result.Match);
        Assert.Equal(["Alpha", "Beta"], result.Candidates.Select(candidate => candidate.Api.Name));
        var explicitApi = resolver.Resolve(Parse("api:bETA:get:GetSubscription:Client"));
        Assert.Null(explicitApi.Error);
        Assert.Same(beta, explicitApi.Match!.Api);
    }

    [Fact]
    public void ReportsUnknownApisIdsAndMethodMismatches()
    {
        var resolver = new EndpointResolver([Named("Sample", Operation("GetAlerts", "/alerts"))]);

        var unknownApi = resolver.Resolve(Parse("api:Missing:get:GetAlerts:Client"));
        Assert.Equal(EndpointResolutionErrorCode.ApiNotFound, unknownApi.Error!.Code);
        Assert.Contains("Missing", unknownApi.Error.Message);
        Assert.Empty(unknownApi.Candidates);

        foreach (var text in new[] { "api:get:GetAlert", "api:post:GetAlerts", "api:get:/unknown" })
        {
            var missing = resolver.Resolve(Parse(text));
            Assert.Null(missing.Match);
            Assert.Equal(EndpointResolutionErrorCode.EndpointNotFound, missing.Error!.Code);
            Assert.Contains("exact OpenAPI path", missing.Error.Message);
        }
    }

    [Fact]
    public void DetectsCaseOnlyOperationIdAndRouteCollisions()
    {
        var resolver = new EndpointResolver([Named("Sample",
            Operation("List", "/items"), Operation("list", "/Items"))]);

        var named = resolver.Resolve(Parse("api:get:List"));
        var routed = resolver.Resolve(Parse("api:get:/items"));

        Assert.Equal(EndpointResolutionErrorCode.AmbiguousEndpoint, named.Error!.Code);
        Assert.Equal(EndpointResolutionErrorCode.AmbiguousEndpoint, routed.Error!.Code);
        Assert.Equal(2, named.Candidates.Count);
        Assert.Equal(2, routed.Candidates.Count);
    }

    [Fact]
    public void RanksSuggestionsAndFiltersByMethodApiAndLimit()
    {
        var resolver = new EndpointResolver([
            Named("Zulu", Operation("ListAlerts", "/a"), Operation("List", "/z"), Operation("ListAll", "/x"),
                Operation("AlertList", "/b"), Operation("ListDraft", "/d", HttpMethod.Post)),
            Named("Alpha", Operation("List", "/a"))
        ]);

        var suggestions = resolver.Suggest("lIsT", new HttpMethod("get"), "zULu", limit: 3);

        Assert.Equal(["List", "ListAlerts", "ListAll"], suggestions.Select(item => item.Endpoint.Operation.OperationId));
        Assert.All(suggestions, item => Assert.IsType<EndpointSelector.OperationId>(item.Selector));
        Assert.Equal(["Alpha", "Zulu"], resolver.Suggest("list", HttpMethod.Get, limit: 2)
            .Select(item => item.Endpoint.Api.Name));
        Assert.Contains(resolver.Suggest("list"), item => item.Endpoint.Operation.OperationId == "AlertList");
        Assert.Empty(resolver.Suggest("absent"));
        Assert.Empty(resolver.Suggest(apiName: "missing"));
        Assert.Empty(resolver.Suggest(limit: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Suggest(limit: -1));
    }

    [Fact]
    public void SuggestsPathsWhenAnOperationLacksAnId()
    {
        var resolver = new EndpointResolver([Named("Sample",
            Operation(null, "/api/alerts"), Operation("GetLocations", "/api/locations"))]);

        var suggestion = Assert.Single(resolver.Suggest("/API/ALE"));

        Assert.Equal("/api/alerts", Assert.IsType<EndpointSelector.Route>(suggestion.Selector).Path);
        Assert.Same(suggestion.Endpoint.Operation,
            resolver.Resolve(new GenerationRequest(HttpMethod.Get, suggestion.Selector, "Sample")).Match!.Operation);
    }

    [Theory]
    [InlineData("sample")]
    [InlineData("SAMPLE")]
    public void RejectsDuplicateApiAliases(string duplicate)
    {
        var exception = Assert.Throws<ArgumentException>(() => new EndpointResolver([
            Named("sample", Operation("First", "/first")),
            Named(duplicate, Operation("Second", "/second"))
        ]));
        Assert.Contains("already registered", exception.Message);
    }

    [Fact]
    public void HandlesAnEmptyCatalog()
    {
        var resolver = new EndpointResolver([]);

        Assert.Empty(resolver.Suggest());
        Assert.Equal(EndpointResolutionErrorCode.EndpointNotFound, resolver.Resolve(Parse("api:Get:List")).Error!.Code);
    }

    private static GenerationRequest Parse(string abbreviation) =>
        Assert.IsType<GenerationRequest>(new AbbreviationParser().Parse(abbreviation).Request);

    private static NamedApiSpecification Named(string name, params ApiOperation[] operations) =>
        new(name, new(name, "v1", operations, new Dictionary<string, ApiSchema>(), new Dictionary<string, ApiSecurityScheme>()));

    private static ApiOperation Operation(string? id, string path, HttpMethod? method = null) =>
        new(id, method ?? HttpMethod.Get, path, null, null, [], [], null, [], []);
}
