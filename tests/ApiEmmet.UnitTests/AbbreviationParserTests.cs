using ApiEmmet.Core.Abbreviations;

namespace ApiEmmet.UnitTests;

public sealed class AbbreviationParserTests
{
    [Theory]
    [InlineData("api:GET:GetLocation", "GET", "GetLocation", null, null)]
    [InlineData(" API:post:CreateSubscription:CSharp ", "POST", "CreateSubscription", null, "CSharp")]
    [InlineData("api:Sample:patch:UpdatePreferences:client", "PATCH", "UpdatePreferences", "Sample", "client")]
    public void ParsesSupportedForms(string text, string method, string operationId, string? apiName, string? template)
    {
        var result = new AbbreviationParser().Parse(text);

        Assert.Null(result.Error);
        var request = Assert.IsType<GenerationRequest>(result.Request);
        Assert.Equal(method, request.Method.Method);
        Assert.Equal(operationId, Assert.IsType<EndpointSelector.OperationId>(request.Endpoint).Id);
        Assert.Equal(apiName, request.ApiName);
        Assert.Equal(template, request.Template);
    }

    [Fact]
    public void ParsesAnExactRouteSelector()
    {
        var result = new AbbreviationParser().Parse("api:Sample:delete:/api/subscriptions/{id}:Client");

        Assert.Null(result.Error);
        Assert.Equal(HttpMethod.Delete, result.Request!.Method);
        Assert.Equal("/api/subscriptions/{id}", Assert.IsType<EndpointSelector.Route>(result.Request.Endpoint).Path);
    }

    [Theory]
    [InlineData("head", "HEAD")]
    [InlineData("options", "OPTIONS")]
    [InlineData("trace", "TRACE")]
    [InlineData("connect", "CONNECT")]
    [InlineData("put", "PUT")]
    [InlineData("query", "QUERY")]
    public void RecognizesAdditionalStandardMethods(string input, string method)
    {
        var result = new AbbreviationParser().Parse($"api:{input}:Check");

        Assert.Null(result.Error);
        Assert.Equal(method, result.Request!.Method.Method);
    }

    [Fact]
    public void AcceptsAnExplicitlyConfiguredExtensionMethod()
    {
        const string text = "api:propfind:FindProperties";
        Assert.Equal(AbbreviationErrorCode.UnsupportedMethod, new AbbreviationParser().Parse(text).Error!.Code);

        var result = new AbbreviationParser([new HttpMethod("PROPFIND")]).Parse(text);

        Assert.Null(result.Error);
        Assert.Equal("PROPFIND", result.Request!.Method.Method);
    }

    [Theory]
    [InlineData(null, AbbreviationErrorCode.EmptyInput, null, "Enter an abbreviation")]
    [InlineData("  ", AbbreviationErrorCode.EmptyInput, null, "Enter an abbreviation")]
    [InlineData("svc:GET:List", AbbreviationErrorCode.InvalidPrefix, 0, "begin")]
    [InlineData("api:GET", AbbreviationErrorCode.InvalidSegmentCount, null, "operationId")]
    [InlineData("api:x:GET:List:client:extra", AbbreviationErrorCode.InvalidSegmentCount, null, "operationId")]
    [InlineData("api::List", AbbreviationErrorCode.MissingSegment, 1, "HTTP method")]
    [InlineData("api:GET:", AbbreviationErrorCode.MissingSegment, 2, "operation ID or route")]
    [InlineData("api:GET:List:", AbbreviationErrorCode.MissingSegment, 3, "template")]
    [InlineData("api::GET:List:client", AbbreviationErrorCode.MissingSegment, 1, "API name")]
    [InlineData("api:x::List:client", AbbreviationErrorCode.MissingSegment, 2, "HTTP method")]
    [InlineData("api:x:get::client", AbbreviationErrorCode.MissingSegment, 3, "operation ID or route")]
    [InlineData("api:x:get:List:", AbbreviationErrorCode.MissingSegment, 4, "template")]
    [InlineData("api:GET: List", AbbreviationErrorCode.InvalidSegment, 2, "whitespace")]
    [InlineData("api:GET:List:cli\nent", AbbreviationErrorCode.InvalidSegment, 3, "whitespace")]
    [InlineData("api:GET:Lis\0t", AbbreviationErrorCode.InvalidSegment, 2, "control")]
    [InlineData("api:GTE:List", AbbreviationErrorCode.UnsupportedMethod, 1, "GTE")]
    [InlineData("api:Sample:G/ET:List:client", AbbreviationErrorCode.UnsupportedMethod, 2, "G/ET")]
    public void ReportsActionableErrors(string? text, AbbreviationErrorCode code, int? index, string message)
    {
        var result = new AbbreviationParser().Parse(text);

        Assert.Null(result.Request);
        var error = Assert.IsType<AbbreviationError>(result.Error);
        Assert.Equal(code, error.Code);
        Assert.Equal(index, error.SegmentIndex);
        Assert.Contains(message, error.Message);
    }
}
