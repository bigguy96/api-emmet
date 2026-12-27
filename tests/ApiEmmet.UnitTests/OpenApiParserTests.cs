using System.Net;
using System.Text;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.UnitTests;

public sealed class OpenApiParserTests
{
    // Supplement the captured SampleApi contract with features its controllers do not declare.
    private const string ExtendedSample = """
        openapi: 3.0.3
        info:
          title: Sample API extensions
          version: v1
        security:
          - token: []
            key: []
          - oauth: ['read:subscriptions']
          - {}
        paths:
          /api/subscriptions/{id}:
            parameters:
              - $ref: '#/components/parameters/SubscriptionId'
              - name: X-Correlation-ID
                in: header
                description: Shared header
                schema: { type: string }
            get:
              operationId: GetSubscription
              summary: Find a subscription
              description: Read subscription data by ID.
              tags: [Subscriptions]
              parameters:
                - name: x-correlation-id
                  in: header
                  description: Operation header
                  required: true
                  schema: { type: string }
                - name: locale
                  in: cookie
                  schema: { type: string }
                - name: include
                  in: query
                  style: form
                  explode: true
                  schema: { type: array, items: { type: string } }
              responses:
                '200':
                  $ref: '#/components/responses/Subscription'
                '4XX':
                  description: Client error
                default:
                  description: Unexpected response
            patch:
              operationId: UpdateSubscriptionPreferences
              security: []
              requestBody:
                $ref: '#/components/requestBodies/Preferences'
              responses:
                '204':
                  description: Updated
        components:
          securitySchemes:
            token:
              type: http
              scheme: bearer
              bearerFormat: JWT
            key:
              type: apiKey
              in: header
              name: X-API-Key
            oauth:
              type: oauth2
              flows:
                clientCredentials:
                  tokenUrl: https://example.invalid/token
                  scopes:
                    'read:subscriptions': Read subscriptions
          parameters:
            SubscriptionId:
              name: id
              in: path
              required: true
              schema: { type: integer, format: int32 }
          responses:
            Subscription:
              description: Subscription
              content:
                application/json:
                  schema:
                    $ref: '#/components/schemas/Subscription'
          requestBodies:
            Preferences:
              required: true
              content:
                application/json:
                  schema:
                    type: object
                    properties:
                      dailyForecasts: { type: boolean, nullable: true }
          schemas:
            Subscription:
              type: object
              required: [id]
              properties:
                id: { type: integer }
                children:
                  type: array
                  items:
                    $ref: '#/components/schemas/Subscription'
                metadata:
                  type: object
                  additionalProperties: { type: string }
        """;

    [Fact]
    public async Task RejectsRedirectResponsesWithoutEchoingQuery()
    {
        using var client = new HttpClient(new StubHttpHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Redirect))));
        var response = await new OpenApiParser(client).ParseUrlAsync(new("https://example.invalid/test?key=TEST_ONLY"));
        Assert.False(response.Success);
        Assert.Contains("redirect", Assert.Single(response.Diagnostics).Message);
        Assert.DoesNotContain("TEST_ONLY", response.Source);
    }

    [Fact]
    public async Task ReadsTheCapturedSampleApiContract()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "SampleApi.openapi.json");
        var result = await new OpenApiParser().ParseFileAsync(path);
        var document = RequireSpecification(result);

        Assert.Equal(path, result.Source);
        Assert.Equal(27, document.Operations.Count);
        Assert.Equal(25, document.Operations.Select(operation => operation.Path).Distinct().Count());
        Assert.Equal(27, document.Operations.Select(operation => operation.OperationId).Distinct().Count());

        var nearby = Find(document, "GetNearbyLocations");
        var radius = Assert.Single(nearby.Parameters, parameter => parameter.Name == "radiusKm");
        Assert.False(radius.Required);
        Assert.Equal(ApiParameterLocation.Query, radius.Location);
        Assert.Equal("500", radius.Schema!.DefaultValueJson);
        Assert.Equal("20100", radius.Schema.Maximum);
        Assert.Contains(ApiSchemaType.Number, radius.Schema.Types);
        Assert.Contains(ApiSchemaType.String, radius.Schema.Types);
        Assert.Equal(2, nearby.Parameters.Count(parameter => parameter.Required));

        var forecast = Find(document, "GetLocationDailyForecast");
        Assert.Equal(ApiParameterLocation.Path, Assert.Single(forecast.Parameters).Location);
        var forecastContent = Assert.Single(forecast.Responses.Single(response => response.StatusCode == "200").Content,
            content => content.ContentType == "application/json");
        Assert.Equal("#/components/schemas/LocationForecastDay", forecastContent.Schema!.Items!.Reference);
        Assert.Equal("date", document.Schemas[forecastContent.Schema.Items.Reference!].Properties["date"].Format);

        var create = Find(document, "CreateSubscription");
        Assert.Equal(HttpMethod.Post, create.Method);
        Assert.Equal(Find(document, "ListSubscriptions").Path, create.Path);
        var requestContent = Assert.Single(create.RequestBody!.Content, content => content.ContentType == "application/json");
        var request = document.Schemas[requestContent.Schema!.Reference!];
        Assert.Contains("name", request.RequiredProperties);
        Assert.Equal(80, request.Properties["name"].MaxLength);
        Assert.Contains(create.Responses, response => response.StatusCode == "201");
        Assert.Contains(create.Responses, response => response.StatusCode == "400");

        var patch = Find(document, "UpdateSubscriptionPreferences");
        Assert.Equal(HttpMethod.Patch, patch.Method);
        var preferences = document.Schemas["#/components/schemas/UpdateSubscriptionPreferencesRequest"];
        Assert.Empty(preferences.RequiredProperties);
        Assert.Contains(ApiSchemaType.Null, preferences.Properties["dailyForecasts"].Types);
        Assert.Contains(ApiSchemaType.Boolean, preferences.Properties["dailyForecasts"].Types);

        Assert.Null(Find(document, "PauseSubscription").RequestBody);
        var delete = Find(document, "DeleteSubscription");
        Assert.Equal(HttpMethod.Delete, delete.Method);
        Assert.Equal(Find(document, "GetSubscription").Path, delete.Path);
        Assert.Empty(delete.Responses.Single(response => response.StatusCode == "204").Content);
        Assert.Empty(document.SecuritySchemes);
    }

    [Fact]
    public async Task ReadsYamlFromAStreamAndNormalizesReferencesAndSecurity()
    {
        using var stream = StreamFrom(ExtendedSample);
        var document = RequireSpecification(await new OpenApiParser().ParseAsync(stream));
        Assert.True(stream.CanRead);

        var get = Find(document, "GetSubscription");
        Assert.Equal("Find a subscription", get.Summary);
        Assert.Equal("Read subscription data by ID.", get.Description);
        Assert.Equal("Subscriptions", Assert.Single(get.Tags));
        Assert.Equal(4, get.Parameters.Count);
        var header = Assert.Single(get.Parameters, parameter => parameter.Location == ApiParameterLocation.Header);
        Assert.Equal("Operation header", header.Description);
        Assert.True(header.Required);
        Assert.Contains(get.Parameters, parameter => parameter.Location == ApiParameterLocation.Cookie);
        var query = Assert.Single(get.Parameters, parameter => parameter.Location == ApiParameterLocation.Query);
        Assert.Equal("Form", query.Style);
        Assert.True(query.Explode);
        Assert.Equal(ApiSchemaType.String, Assert.Single(query.Schema!.Items!.Types));
        Assert.True(Assert.Single(get.Parameters, parameter => parameter.Location == ApiParameterLocation.Path).Required);
        Assert.Contains(get.Responses, response => response.StatusCode == "4XX");
        Assert.Contains(get.Responses, response => response.StatusCode == "default");

        var response = Assert.Single(get.Responses, response => response.StatusCode == "200");
        var reference = Assert.Single(response.Content).Schema!.Reference!;
        var schema = document.Schemas[reference];
        Assert.Equal(reference, schema.Properties["children"].Items!.Reference);
        Assert.Equal(ApiSchemaType.String, Assert.Single(schema.Properties["metadata"].AdditionalProperties!.Types));

        Assert.Equal("bearer", document.SecuritySchemes["token"].Scheme);
        Assert.Equal("X-API-Key", document.SecuritySchemes["key"].Name);
        Assert.Equal(ApiParameterLocation.Header, document.SecuritySchemes["key"].Location);
        Assert.Collection(get.Security,
            alternative => Assert.Equal(["token", "key"], alternative.Requirements.Select(item => item.SchemeId)),
            alternative => Assert.Equal("read:subscriptions", Assert.Single(Assert.Single(alternative.Requirements).Scopes)),
            alternative => Assert.Empty(alternative.Requirements));

        var patch = Find(document, "UpdateSubscriptionPreferences");
        Assert.Empty(patch.Security);
        Assert.Equal(2, patch.Parameters.Count);
        Assert.True(patch.RequestBody!.Required);
        Assert.Contains(ApiSchemaType.Null,
            Assert.Single(patch.RequestBody.Content).Schema!.Properties["dailyForecasts"].Types);
    }

    [Fact]
    public async Task ReadsAFileWithYmlExtension()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, "subscriptions.yml");
            await File.WriteAllTextAsync(path, ExtendedSample);
            var document = RequireSpecification(await new OpenApiParser().ParseFileAsync(path));
            Assert.Equal(2, document.Operations.Count);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task ReadsJsonFromTheCurrentStreamPosition()
    {
        const string prefix = "ignored prefix ";
        const string json = """
            {"openapi":"3.1.0","info":{"title":"Sample","version":"v1"},"paths":{}}
            """;
        using var stream = StreamFrom(prefix + json);
        stream.Position = prefix.Length;

        var document = RequireSpecification(await new OpenApiParser().ParseAsync(stream));

        Assert.Equal("Sample", document.Title);
        Assert.True(stream.CanRead);
    }

    [Fact]
    public async Task ReadsYamlFromAnExtensionlessHttpUrl()
    {
        using var client = new HttpClient(new StubHttpHandler((_, _) => Task.FromResult(new HttpResponseMessage
        {
            Content = new StringContent(ExtendedSample, Encoding.UTF8, "application/yaml")
        })));
        var result = await new OpenApiParser(client).ParseUrlAsync(new("https://example.invalid/openapi?access=private"));
        Assert.Equal("https://example.invalid/openapi", result.Source);
        Assert.Equal(2, RequireSpecification(result).Operations.Count);
    }

    [Fact]
    public async Task ReportsHttpAndFileFailures()
    {
        using var client = new HttpClient(new StubHttpHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound))));
        var parser = new OpenApiParser(client);
        var http = await parser.ParseUrlAsync(new("https://example.invalid/openapi.json"));
        Assert.False(http.Success);
        Assert.Contains("404", Assert.Single(http.Diagnostics).Message);

        var missing = await parser.ParseFileAsync(Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.json"));
        Assert.False(missing.Success);
        Assert.Contains("read the OpenAPI file", Assert.Single(missing.Diagnostics).Message);
    }

    [Theory]
    [InlineData("{ malformed", "invalid start of a property name")]
    [InlineData("openapi: [", "")]
    [InlineData("""{"openapi":"9.9.0","info":{"title":"Sample","version":"v1"},"paths":{}}""", "version")]
    public async Task ReportsMalformedOrUnsupportedInput(string input, string expectedMessage)
    {
        using var stream = StreamFrom(input);
        var result = await new OpenApiParser().ParseAsync(stream);
        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Severity == OpenApiDiagnosticSeverity.Error &&
            !string.IsNullOrWhiteSpace(diagnostic.Message) &&
            diagnostic.Message.Contains(expectedMessage, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("#/components/schemas/Missing")]
    [InlineData("https://example.invalid/schemas.yaml#/components/schemas/Subscription")]
    public async Task ReportsUnresolvedSchemaReferences(string reference)
    {
        using var stream = StreamFrom(ExtendedSample.Replace("#/components/schemas/Subscription", reference,
            StringComparison.Ordinal));
        var result = await new OpenApiParser().ParseAsync(stream);
        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Severity == OpenApiDiagnosticSeverity.Error &&
            diagnostic.Message.Contains(reference, StringComparison.Ordinal) &&
            !string.IsNullOrEmpty(diagnostic.Pointer));
    }

    [Fact]
    public async Task ReportsAnUndefinedSecuritySchemeWithItsLocation()
    {
        using var stream = StreamFrom(ExtendedSample.Replace("- token: []", "- unknown: []", StringComparison.Ordinal));
        var result = await new OpenApiParser().ParseAsync(stream);

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Severity == OpenApiDiagnosticSeverity.Error &&
            diagnostic.Message.Contains("unknown", StringComparison.Ordinal) &&
            diagnostic.Pointer?.Contains("security", StringComparison.OrdinalIgnoreCase) == true);
    }

    [Theory]
    [InlineData("https://synthetic-user:synthetic-pass@example.invalid/contracts.yml?signature=synthetic-query#/components/schemas/Subscription", "https://example.invalid/contracts.yml")]
    [InlineData("//synthetic-user:synthetic-pass@example.invalid/contracts.yml#/components/schemas/Subscription", "example.invalid/contracts.yml")]
    [InlineData("contracts.yml?flag&unrecognized=synthetic-query#/components/schemas/Subscription", "contracts.yml")]
    public async Task RedactsExternalReferenceCredentialsAndKeepsTheDiagnosticPointer(string reference, string safeTarget)
    {
        using var stream = StreamFrom(ExtendedSample.Replace("#/components/schemas/Subscription", reference, StringComparison.Ordinal));
        var result = await new OpenApiParser().ParseAsync(stream);

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Message.Contains(safeTarget, StringComparison.Ordinal) &&
            diagnostic.Pointer?.Contains("/content/", StringComparison.Ordinal) == true);
        Assert.All(result.Diagnostics, diagnostic => Assert.DoesNotContain("synthetic-", diagnostic.ToString()));
    }

    [Theory]
    [InlineData("https://synthetic-user:synthetic-pass@example.invalid/version?key=synthetic-query")]
    [InlineData("Authorization: Bearer synthetic-query")]
    public async Task RedactsCredentialsFromReaderExceptionMessages(string value)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new { openapi = value });
        using var stream = StreamFrom(json);
        var result = await new OpenApiParser().ParseAsync(stream);

        Assert.False(result.Success);
        Assert.NotEmpty(result.Diagnostics);
        Assert.All(result.Diagnostics, diagnostic => Assert.DoesNotContain("synthetic-", diagnostic.ToString()));
    }

    [Theory]
    [InlineData("", "", OpenApiDiagnosticCode.MissingPathParameter, "#/paths/~1items~1{id}/get")]
    [InlineData("""{"name":"id","in":"query","schema":{"type":"string"}}""", "",
        OpenApiDiagnosticCode.MissingPathParameter, "#/paths/~1items~1{id}/get")]
    [InlineData("""{"name":"extra","in":"path","required":true,"schema":{"type":"string"}}""", "",
        OpenApiDiagnosticCode.ExtraPathParameter, "#/paths/~1items~1{id}/parameters/0")]
    [InlineData("""{"name":"id","in":"path","required":true,"schema":{"type":"string"}}""",
        """{"name":"id","in":"path","required":false,"schema":{"type":"string"}}""",
        OpenApiDiagnosticCode.NonrequiredPathParameter, "#/paths/~1items~1{id}/get/parameters/0/required")]
    public async Task ReportsInvalidEffectivePathParameters(
        string pathParameter, string overrideParameter, OpenApiDiagnosticCode code, string pointer)
    {
        using var stream = StreamFrom(PathParameterSpec(pathParameter, overrideParameter));
        var result = await new OpenApiParser().ParseAsync(stream);

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == code && diagnostic.Pointer == pointer);
    }

    [Fact]
    public async Task UsesEffectivePathParameterOverrides()
    {
        using var stream = StreamFrom(PathParameterSpec(
            """{"name":"id","in":"path","required":false,"schema":{"type":"string"}}""",
            """{"name":"id","in":"path","required":true,"schema":{"type":"integer","format":"int32"}}"""));
        var document = RequireSpecification(await new OpenApiParser().ParseAsync(stream));

        var parameter = Assert.Single(Assert.Single(document.Operations).Parameters);
        Assert.True(parameter.Required);
        Assert.Equal(ApiSchemaType.Integer, Assert.Single(parameter.Schema!.Types));
    }

    private static string PathParameterSpec(string pathParameter, string overrideParameter) =>
        $$"""
        {
          "openapi":"3.1.0","info":{"title":"Parameters","version":"1"},
          "paths": {
            "/items/{id}": {
              "parameters":[{{pathParameter}}],
              "get": {
                "parameters":[{{overrideParameter}}],
                "responses": {
                  "204":{"description":"Done"}
                }
              }
            }
          }
        }
        """;

    [Fact]
    public async Task PropagatesCancellationDuringAnHttpRequest()
    {
        using var cancellation = new CancellationTokenSource();
        using var client = new HttpClient(new StubHttpHandler(async (_, token) =>
        {
            await cancellation.CancelAsync();
            token.ThrowIfCancellationRequested();
            return new HttpResponseMessage();
        }));
        var parser = new OpenApiParser(client);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            parser.ParseUrlAsync(new("https://example.invalid/openapi"), cancellation.Token));
    }

    [Fact]
    public async Task PreservesOwnershipOfAnAlreadyCancelledStream()
    {
        using var stream = StreamFrom(ExtendedSample);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new OpenApiParser().ParseAsync(stream, new CancellationToken(canceled: true)));
        Assert.True(stream.CanRead);
        Assert.Equal(0, stream.Position);
    }

    private static MemoryStream StreamFrom(string text) => new(Encoding.UTF8.GetBytes(text));

    private static ApiOperation Find(OpenApiSpecification document, string operationId) =>
        Assert.Single(document.Operations, operation => operation.OperationId == operationId);

    private static OpenApiSpecification RequireSpecification(OpenApiParseResult result)
    {
        Assert.True(result.Success, string.Join(Environment.NewLine,
            result.Diagnostics.Select(diagnostic => $"{diagnostic.Pointer}: {diagnostic.Message}")));
        return Assert.IsType<OpenApiSpecification>(result.Specification);
    }

    private sealed class StubHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => send(request, cancellationToken);
    }
}
