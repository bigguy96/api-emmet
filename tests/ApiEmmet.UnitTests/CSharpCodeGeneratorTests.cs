using System.Globalization;
using System.Net;
using System.Reflection;
using System.Runtime.Loader;
using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.Generation;
using ApiEmmet.Core.OpenApi;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ApiEmmet.UnitTests;

public sealed class CSharpCodeGeneratorTests
{
    internal const string SampleDtos = """
        public record Alert(string Id, string LocationId, string Severity, string Title, DateTimeOffset IssuedAt, DateTimeOffset ExpiresAt);
        public record AlertAdvice(string AlertId, string[] Instructions);
        public record AlertSeverityCount(string Severity, int Count);
        public record AlertSummary(int Total, int Active, int Expired, AlertSeverityCount[] BySeverity);
        public record AlertTimeline(string AlertId, AlertTimelineEntry[] Entries);
        public record AlertTimelineEntry(DateTimeOffset At, string Event);
        public record ChangeSubscriptionLocationRequest(string LocationId);
        public record Country(string Code, string Name);
        public record CreateSubscriptionRequest(string Name, string LocationId);
        public record Location(string Id, string Name, Country Country, double Latitude, double Longitude);
        public record LocationConditions(int TemperatureC, string Summary);
        public record LocationForecastDay(DateOnly Date, int LowTemperatureC, int HighTemperatureC, string Summary);
        public record LocationForecastHour(DateTimeOffset TimeUtc, int TemperatureC, string Summary);
        public record LocationForecastSummary(DateOnly StartDate, DateOnly EndDate, int LowTemperatureC, int HighTemperatureC);
        public record NearbyLocation(Location Location, double DistanceKm);
        public record SubscriptionPreferences(bool DailyForecasts, bool SevereWeatherAlerts);
        public record SubscriptionSummary(int Total, int Active, int Paused);
        public record UpdateSubscriptionPreferencesRequest(bool? DailyForecasts, bool? SevereWeatherAlerts);
        public record WeatherForecast(DateOnly Date, int TemperatureC, int TemperatureF, string? Summary);
        public record WeatherSubscription(int Id, string Name, string LocationId, bool IsPaused, SubscriptionPreferences Preferences);
        """;

    private static readonly Lazy<MetadataReference[]> References = new(() =>
        Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "refs"), "*.dll")
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)).ToArray());

    private static readonly ApiSchema StringSchema = new() { Types = [ApiSchemaType.String] };
    private static readonly ApiSchema IntegerSchema = new() { Types = [ApiSchemaType.Integer] };
    private static readonly ApiSchema Strings = new() { Types = [ApiSchemaType.Array], Items = StringSchema };

    [Fact]
    public async Task CompilesServiceMethodsForAllSampleApiOperations()
    {
        var sample = (await new OpenApiParser().ParseFileAsync(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "SampleApi.openapi.json"))).Specification!;
        var generator = new CSharpCodeGenerator();
        var api = new NamedApiSpecification("Sample", sample);
        var resolver = new EndpointResolver([api]);
        List<string> methods = [];
        foreach (var operation in sample.Operations)
        {
            var request = new AbbreviationParser().Parse($"api:{operation.Method}:{operation.OperationId}:csharp-service").Request!;
            var match = resolver.Resolve(request).Match!;
            methods.Add(RequireCode(await generator.GenerateAsync(match, request.Template)));
        }

        Assert.Equal(27, methods.Count);
        Assert.Contains(methods, method => method.Contains("Task<LocationForecastDay[]>", StringComparison.Ordinal));
        Assert.Contains(methods, method => method.Contains("Task DeleteSubscriptionAsync", StringComparison.Ordinal));
        using var assembly = Compile(string.Join("\n", methods), SampleDtos);
    }

    [Fact]
    public async Task CompilesInlineCodeWithExplicitInputsAndACollectionResult()
    {
        var operation = Endpoint("Find", HttpMethod.Get, "/items/{id}",
            [Parameter("id", ApiParameterLocation.Path, IntegerSchema, required: true),
             Parameter("category", ApiParameterLocation.Query, StringSchema)],
            [Response("200", Strings)]);
        var snippet = RequireCode(await new CSharpCodeGenerator().GenerateAsync(operation, "csharp-inline.sbn"));

        Assert.DoesNotContain("public static", snippet);
        Assert.Contains("string[] result", snippet);
        using var assembly = Compile($$"""
            public static async Task<string[]> Find(HttpClient httpClient, int id, string? category, CancellationToken cancellationToken)
            {
                {{snippet}}
                return result;
            }
            """);
    }

    [Fact]
    public async Task EncodesParametersAndHandlesTypedAndEmptyResponses()
    {
        var operation = Endpoint("Find", HttpMethod.Get, "/items/{id}",
            [
                Parameter("id", ApiParameterLocation.Path, StringSchema, required: true),
                Parameter("x y", ApiParameterLocation.Query, Strings, explode: true),
                Parameter("columns", ApiParameterLocation.Query, Strings),
                Parameter("threshold", ApiParameterLocation.Query, new() { Types = [ApiSchemaType.Number] }),
                Parameter("optional", ApiParameterLocation.Query, StringSchema)
            ],
            [Response("200", IntegerSchema), Response("204")]);
        var method = RequireCode(await new CSharpCodeGenerator().GenerateAsync(operation));
        using var assembly = Compile(method);
        var status = HttpStatusCode.OK;
        string? sentUri = null;
        using var client = Client((request, _) =>
        {
            sentUri = request.RequestUri!.AbsoluteUri;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent("42") });
        });
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-CA");
            var arguments = new object?[] { client, "a/b ?", new[] { "a b", "x&y" }, new[] { "a,b", "c" },
                1.5, null, CancellationToken.None };
            Assert.Equal(42, Assert.IsType<int>(await assembly.InvokeAsync("FindAsync", arguments)));
            Assert.Equal("https://example.invalid/base/items/a%2Fb%20%3F?x%20y=a%20b&x%20y=x%26y&columns=a%2Cb,c&threshold=1.5",
                sentUri);

            status = HttpStatusCode.NoContent;
            Assert.Null(await assembly.InvokeAsync("FindAsync", arguments));
            arguments[1] = "..";
            await Assert.ThrowsAsync<ArgumentException>(() => assembly.InvokeAsync("FindAsync", arguments));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public async Task SendsVendorJsonWithInjectedAuthenticationAndHonorsCancellation()
    {
        var endpoint = Endpoint("Create", HttpMethod.Post, "/items", [],
            [new("201", null, [new("application/json; charset=utf-8", StringSchema)])],
            new ApiRequestBody(null, true, [new("application/vnd.sample+json; charset=utf-8", StringSchema)]),
            [new([new("bearer", ["items:write"])])]);
        var generator = new CSharpCodeGenerator();
        var method = RequireCode(await generator.GenerateAsync(endpoint));
        Assert.DoesNotContain("Bearer", method);
        Assert.DoesNotContain("items:write", method);
        using var assembly = Compile(method);
        using var cancellation = new CancellationTokenSource();
        int sent = 0;
        using var client = Client(async (request, token) =>
        {
            sent++;
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("application/json", Assert.Single(request.Headers.Accept).MediaType);
            Assert.Equal("utf-8", Assert.Single(request.Headers.Accept).CharSet);
            Assert.Equal("application/vnd.sample+json", request.Content!.Headers.ContentType!.MediaType);
            Assert.Equal("utf-8", request.Content.Headers.ContentType.CharSet);
            Assert.Equal("\"new item\"", await request.Content.ReadAsStringAsync(token));
            Assert.Equal("configured", Assert.Single(request.Headers.GetValues("X-Request-Auth")));
            return new HttpResponseMessage(HttpStatusCode.Created) { Content = new StringContent("\"created\"") };
        });
        Func<HttpRequestMessage, CancellationToken, ValueTask> authenticate = (request, token) =>
        {
            Assert.Equal(cancellation.Token, token);
            token.ThrowIfCancellationRequested();
            request.Headers.Add("X-Request-Auth", "configured");
            return ValueTask.CompletedTask;
        };

        Assert.Equal("created", await assembly.InvokeAsync("CreateAsync", client, "new item", authenticate, cancellation.Token));
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            assembly.InvokeAsync("CreateAsync", client, "new item", null, cancellation.Token));
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            assembly.InvokeAsync("CreateAsync", client, "new item", authenticate, cancellation.Token));
        Assert.Equal(1, sent);

        var handlerMode = RequireCode(await generator.GenerateAsync(endpoint,
            options: new(CSharpAuthenticationMode.HttpClientHandler)));
        Assert.DoesNotContain("authenticate", handlerMode);
        using var handlerAssembly = Compile(handlerMode);
    }

    [Fact]
    public async Task ReportsFailedHttpResponsesWithoutDeserializingThem()
    {
        var endpoint = Endpoint("Delete", HttpMethod.Delete, "/items", [], [Response("204")]);
        var method = RequireCode(await new CSharpCodeGenerator().GenerateAsync(endpoint));
        using var assembly = Compile(method);
        using var client = Client((request, _) =>
        {
            Assert.Equal(HttpMethod.Delete, request.Method);
            Assert.Null(request.Content);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            assembly.InvokeAsync("DeleteAsync", client, CancellationToken.None));
        Assert.Equal(HttpStatusCode.NotFound, exception.StatusCode);
    }

    [Fact]
    public async Task ReadsCustomTemplatesAndReportsMissingFilesAndScriptErrors()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var generator = new CSharpCodeGenerator(directory.FullName);
            var endpoint = Endpoint("Delete", HttpMethod.Delete, "/items", [], [Response("204")]);
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "custom.sbn"),
                "// {{ model.http_method }} {{ model.method_name }}");
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "bad-syntax.sbn"), "{{ if }}");
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "bad-member.sbn"), "{{ model.missing_member }}");
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "bad-include.sbn"), "{{ include '../outside.sbn' }}");

            Assert.Equal("// Delete DeleteAsync\n", RequireCode(await generator.GenerateAsync(endpoint, "custom")));
            await AssertDiagnostic("missing", CodeGenerationErrorCode.TemplateLoad);
            await AssertDiagnostic("bad-syntax", CodeGenerationErrorCode.TemplateParse);
            await AssertDiagnostic("bad-member", CodeGenerationErrorCode.TemplateRender);
            await AssertDiagnostic("bad-include", CodeGenerationErrorCode.TemplateRender);

            async Task AssertDiagnostic(string template, CodeGenerationErrorCode code)
            {
                var result = await generator.GenerateAsync(endpoint, template);
                Assert.Null(result.Code);
                Assert.Contains(result.Diagnostics, item => item.Code == code && item.Template == $"{template}.sbn" &&
                    !string.IsNullOrWhiteSpace(item.Message));
            }
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("../outside")]
    [InlineData("..\\outside.sbn")]
    [InlineData("/tmp/outside.sbn")]
    [InlineData("C:\\outside.sbn")]
    [InlineData("custom.cs")]
    [InlineData("csharp-service.sbn:stream")]
    [InlineData("NUL.sbn")]
    public async Task RejectsInvalidTemplateNames(string name)
    {
        var result = await new CSharpCodeGenerator().GenerateAsync(
            Endpoint("Delete", HttpMethod.Delete, "/items", [], [Response("204")]), name);
        Assert.Null(result.Code);
        Assert.Equal(CodeGenerationErrorCode.InvalidTemplateName, Assert.Single(result.Diagnostics).Code);
    }

    [Fact]
    public async Task ReportsUnsupportedOperationsAndMissingPathParameters()
    {
        var generator = new CSharpCodeGenerator();
        var endpoint = Endpoint("Get", HttpMethod.Get, "/items/{id}", [], [Response("200", StringSchema)]);
        var missing = await generator.GenerateAsync(endpoint);
        Assert.Contains("no matching parameter", Assert.Single(missing.Diagnostics).Message);
        var unsupported = await generator.GenerateAsync(endpoint with
        {
            Operation = endpoint.Operation with { Method = HttpMethod.Head }
        });
        Assert.Equal(CodeGenerationErrorCode.UnsupportedOperation, Assert.Single(unsupported.Diagnostics).Code);
        Assert.Contains("HEAD", unsupported.Diagnostics[0].Message);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            generator.GenerateAsync(endpoint, cancellationToken: new CancellationToken(canceled: true)));
    }

    [Theory]
    [InlineData("""["string","null"]""", "\"string\"")]
    [InlineData("\"string\"", """["string","null"]""")]
    public async Task ReferenceTypeSiblingsCanNarrowNullabilityWithoutWideningIt(string targetType, string siblingType)
    {
        var endpoint = await ParseReferenceFixture(targetType, $"\"type\":{siblingType}");
        var schema = endpoint.Operation.Responses[0].Content[0].Schema!;
        Assert.Equal("#/components/schemas/Text", schema.Reference);
        Assert.True(schema.ReferenceSiblings.ContainsKey("type"));

        var code = RequireCode(await new CSharpCodeGenerator().GenerateAsync(endpoint));
        Assert.Contains("Task<string> FetchAsync", code);
        Assert.DoesNotContain("Task<string?>", code);
        using var assembly = Compile(code);
    }

    [Theory]
    [InlineData("\"minLength\":3", "minLength")]
    [InlineData("\"not\":{\"type\":\"integer\"}", "not")]
    [InlineData("\"prefixItems\":[{\"type\":\"string\"}]", "prefixItems")]
    [InlineData("\"const\":null", "const")]
    [InlineData("\"type\":\"integer\"", "beyond supported nullability")]
    public async Task PreservesAndDiagnosesReferenceSiblingsOutsideTheSupportedProjection(
        string sibling, string diagnosticText)
    {
        var endpoint = await ParseReferenceFixture("\"string\"", sibling);
        var schema = endpoint.Operation.Responses[0].Content[0].Schema!;
        using var source = System.Text.Json.JsonDocument.Parse("{" + sibling + "}");
        Assert.True(schema.ReferenceSiblings.ContainsKey(Assert.Single(source.RootElement.EnumerateObject()).Name));

        var result = await new CSharpCodeGenerator().GenerateAsync(endpoint);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Null(result.Code);
        Assert.Equal(CodeGenerationErrorCode.UnsupportedOperation, diagnostic.Code);
        Assert.Contains(diagnosticText, diagnostic.Message);
    }

    [Fact]
    public async Task DisambiguatesGeneratedMethodNamesStablyAndCompilesThemTogether()
    {
        var first = Endpoint("get-item", HttpMethod.Get, "/first", [], [Response("200", StringSchema)]).Operation;
        var second = Endpoint("get_item", HttpMethod.Get, "/second", [], [Response("200", StringSchema)]).Operation;
        var reservedName = Endpoint("get-item2", HttpMethod.Get, "/third", [], [Response("200", StringSchema)]).Operation;
        var firstOrder = await Generate([first, second, reservedName]);
        var secondOrder = await Generate([reservedName, second, first]);

        Assert.Equal(firstOrder[first], secondOrder[first]);
        Assert.Equal(firstOrder[second], secondOrder[second]);
        Assert.Equal(firstOrder[reservedName], secondOrder[reservedName]);
        Assert.Contains("GetItemAsync(", firstOrder[first]);
        Assert.Contains("GetItem3Async(", firstOrder[second]);
        Assert.Contains("GetItem2Async(", firstOrder[reservedName]);
        using var compiled = Compile(string.Join("\n", firstOrder.Values));

        async Task<Dictionary<ApiOperation, string>> Generate(ApiOperation[] operations)
        {
            var specification = new OpenApiSpecification("Collision", "1", operations,
                new Dictionary<string, ApiSchema>(), new Dictionary<string, ApiSecurityScheme>());
            var api = new NamedApiSpecification("collision", specification);
            var generator = new CSharpCodeGenerator();
            var generated = new Dictionary<ApiOperation, string>();
            foreach (var operation in operations)
            {
                generated.Add(operation, RequireCode(await generator.GenerateAsync(new(api, operation))));
            }

            return generated;
        }
    }

    [Fact]
    public async Task RejectsExcessiveTypeDepthBeforeRendering()
    {
        var schema = new ApiSchema { Types = [ApiSchemaType.Integer] };
        for (var i = 0; i < 140; i++)
            schema = new() { Types = [ApiSchemaType.Array], Items = schema };
        var endpoint = Endpoint("Deep", HttpMethod.Get, "/deep", [], [Response("200", schema)]);
        var result = await new CSharpCodeGenerator().GenerateAsync(endpoint);
        Assert.Null(result.Code);
        Assert.Contains("128", Assert.Single(result.Diagnostics).Message);
    }

    [Fact]
    public async Task ReportsAmbiguousDtoNamesBeforeEmittingCode()
    {
        const string first = "#/components/schemas/pet-item";
        const string second = "#/components/schemas/pet_item";
        var endpoint = Endpoint("Fetch", HttpMethod.Get, "/pets", [], [Response("200", new() { Reference = first })]);
        var specification = endpoint.Api.Specification with
        {
            Schemas = new Dictionary<string, ApiSchema>
            {
                [first] = new() { Types = [ApiSchemaType.Object] },
                [second] = new() { Types = [ApiSchemaType.Object] }
            }
        };

        var result = await new CSharpCodeGenerator().GenerateAsync(endpoint with
        {
            Api = endpoint.Api with { Specification = specification }
        });
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Null(result.Code);
        Assert.Contains("PetItem", diagnostic.Message);
        Assert.Contains(first, diagnostic.Message);
        Assert.Contains(second, diagnostic.Message);
    }

    private static async Task<EndpointMatch> ParseReferenceFixture(string targetType, string sibling)
    {
        var json = $$"""
            {
              "openapi":"3.1.0","info":{"title":"Schema references","version":"1"},
              "paths": {
                "/text": {
                  "get": {
                    "operationId": "Fetch",
                    "responses": {
                      "200": {
                        "description": "OK",
                        "content": {
                          "application/json": {
                            "schema": { "$ref": "#/components/schemas/Text", {{sibling}} }
                          }
                        }
                      }
                    }
                  }
                }
              },
              "components": {
                "schemas": {
                  "Text": { "type": {{targetType}} }
                }
              }
            }
            """;
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));
        var parsed = await new OpenApiParser().ParseAsync(stream);
        Assert.True(parsed.Success, string.Join("\n", parsed.Diagnostics));
        return new(new NamedApiSpecification("reference", parsed.Specification!), Assert.Single(parsed.Specification!.Operations));
    }

    private static EndpointMatch Endpoint(string id, HttpMethod method, string path, ApiParameter[] parameters,
        ApiResponse[] responses, ApiRequestBody? body = null, ApiSecurityAlternative[]? security = null)
    {
        var operation = new ApiOperation(id, method, path, null, null, [], parameters, body, responses, security ?? []);
        var api = new OpenApiSpecification("Test", "v1", [operation],
            new Dictionary<string, ApiSchema>(), new Dictionary<string, ApiSecurityScheme>());
        return new(new NamedApiSpecification("test", api), operation);
    }

    private static ApiParameter Parameter(string name, ApiParameterLocation location, ApiSchema schema,
        bool required = false, bool explode = false) =>
        new(name, location, null, required, null, explode, false, schema, []);

    private static ApiResponse Response(string status, ApiSchema? schema = null) =>
        new(status, null, schema is null ? [] : [new("application/json", schema)]);

    internal static string RequireCode(CodeGenerationResult result)
    {
        Assert.True(result.Success, string.Join("\n", result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        return result.Code!;
    }

    private static HttpClient Client(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) =>
        new(new StubHandler(send)) { BaseAddress = new Uri("https://example.invalid/base/") };

    internal static CompiledCode Compile(string methods, string dtos = "", IReadOnlyList<string>? companions = null)
    {
        var source = $$"""
            using System;
            using System.Net.Http;
            using System.Threading;
            using System.Threading.Tasks;
            {{dtos}}
            public static class GeneratedClient
            {
            {{methods}}
            }
            """;
        return CompileDocuments([source, .. companions ?? []]);
    }

    internal static CompiledCode CompileDocuments(IEnumerable<string> sources)
    {
        var documents = sources.ToArray();
        var compilation = CSharpCompilation.Create("ApiEmmet.Units.Generated",
            documents.Select(source => CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.CSharp14))),
            References.Value, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable, generalDiagnosticOption: ReportDiagnostic.Error));
        using var image = new MemoryStream();
        var emit = compilation.Emit(image);
        Assert.True(emit.Success, string.Join("\n", emit.Diagnostics) + "\n" + string.Join("\n", documents.Take(3)));
        image.Position = 0;
        return new CompiledCode(image);
    }

    internal sealed class CompiledCode : IDisposable
    {
        private readonly AssemblyLoadContext _context = new(null, isCollectible: true);
        public Assembly Assembly { get; }

        public CompiledCode(Stream image) => Assembly = _context.LoadFromStream(image);

        public async Task<object?> InvokeAsync(string method, params object?[] arguments)
        {
            var info = Assembly.GetType("GeneratedClient", true)!.GetMethod(method, BindingFlags.Public | BindingFlags.Static)!;
            var task = (Task)info.Invoke(null, arguments)!;
            await task;
            return info.ReturnType.GetProperty("Result")?.GetValue(task);
        }

        public void Dispose() => _context.Unload();
    }

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => send(request, cancellationToken);
    }
}
