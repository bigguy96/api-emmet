using System.Diagnostics;
using System.Globalization;
using System.IO.Pipelines;
using System.Net;
using System.Text;
using System.Text.Json;
using ApiEmmet.Server;

namespace ApiEmmet.UnitTests;

public sealed class ServerProtocolTests
{
    private static readonly string SampleSpec = Path.Combine(AppContext.BaseDirectory, "Fixtures", "SampleApi.openapi.json");

    [Fact]
    public async Task OversizeResultReturnsOnlyBoundedError()
    {
        using var output = new MemoryStream();
        using var handler = new StdioMessageHandler(Stream.Null, output, new StreamJsonRpc.SystemTextJsonFormatter(), 1024);
        await handler.WriteAsync(new StreamJsonRpc.Protocol.JsonRpcResult
        {
            RequestId = new(41L),
            Result = new string('a', 17 * 1024 * 1024)
        }, default);
        Assert.InRange(output.Length, 1, 1024);
        var response = Encoding.UTF8.GetString(output.ToArray());
        Assert.Contains("\"id\":41", response);
        Assert.Contains("-32603", response);
    }

    [Fact]
    public void ResponseLimitRejectsHugeHintsAndCumulativeOverflow()
    {
        var buffer = new StdioMessageHandler.ResponseBuffer();
        Assert.Throws<StdioMessageHandler.ResponseLimitException>(() => buffer.GetMemory(int.MaxValue));
        buffer.GetMemory(1);
        buffer.Advance(1);
        Assert.Throws<StdioMessageHandler.ResponseLimitException>(() => buffer.Advance(16 * 1024 * 1024));
        Assert.Equal(1, buffer.WrittenMemory.Length);
    }

    private static JsonElement Contract() => JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "protocol-v1.json")));

    private static void AssertContract(JsonElement expected, JsonElement actual)
    {
        Assert.Equal(expected.ValueKind, actual.ValueKind);
        if (expected.ValueKind == JsonValueKind.Object)
        {
            foreach (var field in expected.EnumerateObject())
            {
                Assert.True(actual.TryGetProperty(field.Name, out var value), $"{field.Name} missing in {actual}");
                AssertContract(field.Value, value);
            }
        }
        else if (expected.ValueKind == JsonValueKind.Array)
        {
            Assert.Equal(expected.GetArrayLength(), actual.GetArrayLength());
            for (int i = 0; i < expected.GetArrayLength(); i++) AssertContract(expected[i], actual[i]);
        }
        else Assert.True(JsonElement.DeepEquals(expected, actual), $"Expected {expected}, got {actual}");
    }

    [Fact]
    public async Task ReplaysSharedProtocolV1()
    {
        await using var server = new ServerProcess();
        foreach (var exchange in Contract().GetProperty("exchanges").EnumerateArray())
        {
            await server.Client.SendBodyAsync(exchange.GetProperty("request").GetRawText());
            var actual = await server.Client.ReceiveAsync();
            AssertContract(exchange.GetProperty("response"), actual);
            if (exchange.TryGetProperty("codeSha256", out var digest))
            {
                var code = Result(actual).GetProperty("code").GetString()!.Replace("\r\n", "\n");
                Assert.Equal(digest.GetString(), Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(code))));
            }
            if (exchange.TryGetProperty("contains", out var marker))
                Assert.Contains(marker.GetString()!, Result(actual).GetRawText());
        }
        Assert.Equal(0, await server.WaitForExitAsync());
        Assert.True(await server.Client.IsAtEndAsync());
        Assert.Empty(await server.Stderr);
    }

    [Fact]
    public async Task PreservesConcurrentIdsAndLargeResponsesThenHandlesClientEof()
    {
        await using var server = new ServerProcess("--max-message-bytes", "512");
        var rpc = server.Client;
        Result(await rpc.CallAsync("initialize", new { protocolVersion = 1 }));
        Result(await rpc.CallAsync("api/load", new { alias = "sample", path = SampleSpec }));
        for (int i = 0; i < 8; i++)
            await rpc.SendRequestAsync("template/preview", new
            {
                abbreviation = "api:sample:GET:GetAlertSeverities:csharp-service",
                generationOptions = new { selection = new { profile = i % 2 == 0 ? "csharp-net472" : "csharp-net10" } }
            }, 100 + i);

        var seen = new HashSet<int>();
        for (int i = 0; i < 8; i++)
        {
            var response = await rpc.ReceiveAsync();
            var id = response.GetProperty("id").GetInt32();
            Assert.InRange(id, 100, 107);
            Assert.True(seen.Add(id));
            var code = Result(response).GetProperty("code").GetString()!;
            Assert.True(code.Length > 512);
            Assert.Equal(id % 2 == 0, code.Contains("Newtonsoft.Json"));
        }
        server.CloseInput();
        Assert.Equal(0, await server.WaitForExitAsync());
        Assert.True(await rpc.IsAtEndAsync());
        Assert.Empty(await server.Stderr);
    }

    [Fact]
    public async Task ExposesTransferMetadataAndReturnsSupportSourceWithoutFileData()
    {
        await using var server = new ServerProcess();
        var rpc = server.Client;
        var initialized = Result(await rpc.CallAsync("initialize", new { protocolVersion = 1 }));
        Assert.True(initialized.GetProperty("capabilities").GetProperty("fileTransferGeneration").GetBoolean());
        Result(await rpc.CallAsync("api/load", new
        {
            alias = "scans", path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Compatibility", "imaging.yaml")
        }));
        var inspected = Result(await rpc.CallAsync("endpoint/inspect",
            new { alias = "scans", method = "POST", operationId = "upload-scan" }));
        Assert.True(inspected.GetProperty("endpoint").GetProperty("upload").GetBoolean());
        var field = inspected.GetProperty("requestBody").GetProperty("content")[0].GetProperty("transfer").GetProperty("fields")[0];
        Assert.Equal("file", field.GetProperty("kind").GetString());
        Assert.False(field.GetProperty("required").GetBoolean());
        var generated = Result(await rpc.CallAsync("abbreviation/expand", new
        {
            abbreviation = "api:scans:GET:download_scan:csharp-inline",
            generationOptions = new { responseMediaType = "image/tiff", downloadStrategy = "owned", includeDownloadMetadata = true }
        }));
        Assert.Contains("ReadAsStreamAsync", generated.GetProperty("code").GetString());
        Assert.Equal("ApiEmmetTransferSupport.cs", generated.GetProperty("supportFiles")[0].GetProperty("fileName").GetString());
        Assert.True(Result(await rpc.CallAsync("endpoint/inspect",
            new { alias = "scans", method = "GET", operationId = "download_scan" }))
            .GetProperty("endpoint").GetProperty("download").GetBoolean());
        await server.AssertShutdownAsync();
        Assert.Empty(await server.Stderr);
    }

    [Fact]
    public async Task NegotiatesAuthenticationMetadataAndGenerationOptionsOverStdio()
    {
        await using var server = new ServerProcess();
        var rpc = server.Client;
        var initialized = Result(await rpc.CallAsync("initialize", new { protocolVersion = 1 }));
        Assert.True(initialized.GetProperty("capabilities").GetProperty("authenticationGeneration").GetBoolean());
        Result(await rpc.CallAsync("api/load", new { alias = "registry", path = AuthenticationGenerationTests.Fixture }));
        var schemes = Result(await rpc.CallAsync("security/list", new { alias = "registry", limit = 20 }));
        Assert.Contains(schemes.GetProperty("strategies").EnumerateArray(), item => item.GetString() == "credentialProvider");
        var oauth = schemes.GetProperty("schemes").EnumerateArray().Single(item =>
            item.GetProperty("scheme").GetProperty("id").GetString() == "oauth");
        Assert.Equal(4, oauth.GetProperty("scheme").GetProperty("flows").GetArrayLength());
        Assert.DoesNotContain("SYNTHETIC_", schemes.GetRawText());
        var endpoint = Result(await rpc.CallAsync("endpoint/inspect",
            new { alias = "registry", method = "POST", operationId = "Publish" }));
        Assert.True(endpoint.GetProperty("authentication")[2].GetProperty("anonymous").GetBoolean());
        Assert.Equal("Include trace context", endpoint.GetProperty("parameters").EnumerateArray()
            .Single(p => p.GetProperty("name").GetString() == "X-Trace").GetProperty("description").GetString());
        var starter = Result(await rpc.CallAsync("template/scaffold", new { id = "starter", displayName = "My DTO", mode = "dto" }));
        using var manifest = JsonDocument.Parse(starter.GetProperty("manifest.json").GetString()!);
        Assert.Equal("My DTO", manifest.RootElement.GetProperty("displayName").GetString());
        Assert.Equal("dto", manifest.RootElement.GetProperty("modes")[0].GetString());
        var batch = Result(await rpc.CallAsync("schema/generateSelected", new {
            alias = "registry", schemas = new[] { "Document", "HeaderOptions" }, options = new { layout = "multipleFiles" } }));
        Assert.Contains(batch.GetProperty("files").EnumerateArray(), f => f.GetProperty("code").GetString()!.Contains("class Document", StringComparison.Ordinal));
        // HeaderOptions is a dictionary mapping and needs no standalone declaration.
        Assert.Empty(batch.GetProperty("diagnostics").EnumerateArray());
        Assert.Contains(endpoint.GetProperty("parameters").EnumerateArray(), parameter =>
            parameter.GetProperty("name").GetString() == "x-correlation-id" && parameter.GetProperty("required").GetBoolean());
        Assert.DoesNotContain("SYNTHETIC_", endpoint.GetRawText());
        const string abbreviation = "api:registry:POST:Publish:csharp-service";
        var legacy = Result(await rpc.CallAsync("abbreviation/expand", new { abbreviation }));
        Assert.Contains("await authenticate(", legacy.GetProperty("code").GetString());
        var opts = new { authentication = "credentialProvider", authenticationAlternative = 0, includeOptionalHeaders = false };
        var generated = Result(await rpc.CallAsync("schema/generateDependencies",
            new { abbreviation, includeMethod = true, generationOptions = opts }));
        var code = generated.GetProperty("files")[0].GetProperty("code").GetString();
        Assert.Contains("AllowAutoRedirect = false", code);
        Assert.Contains("x-correlation-id", code);
        Assert.DoesNotContain("X-Trace", code);
        Assert.Equal("generationFailed", ErrorData(await rpc.CallAsync("abbreviation/expand",
            new { abbreviation = "api:registry:GET:Digest:csharp-service",
                generationOptions = new { authentication = "credentialProvider" } })));
        await server.AssertShutdownAsync();
        Assert.Empty(await server.Stderr);
    }

    [Fact]
    public async Task DiscoversAndGeneratesDtosOverStdioWithoutWritingToTheWorkspace()
    {
        await using var server = new ServerProcess();
        var rpc = server.Client;
        var initialized = Result(await rpc.CallAsync("initialize", new { protocolVersion = 1 }));
        Assert.True(initialized.GetProperty("capabilities").GetProperty("dtoGeneration").GetBoolean());
        var folder = Directory.CreateTempSubdirectory("api-emmet dto rpc ");
        try
        {
            var spec = Path.Combine(folder.FullName, "cargo.yaml");
            await File.WriteAllTextAsync(spec, DtoGeneratorTests.Document);
            Result(await rpc.CallAsync("api/load", new { alias = "cargo", path = spec }));
            Result(await rpc.CallAsync("api/load", new { alias = "sample", path = SampleSpec }));
            var list = Result(await rpc.CallAsync("schema/list", new { alias = "cargo", limit = 1 }));
            Assert.Equal(1, list.GetProperty("nextOffset").GetInt32());
            var search = Result(await rpc.CallAsync("schema/search", new { query = "WeatherForecast", limit = 10 }));
            Assert.Equal("sample", search.GetProperty("schemas")[0].GetProperty("alias").GetString());
            var inspect = Result(await rpc.CallAsync("schema/inspect", new { alias = "cargo", schema = "CargoBase" }));
            Assert.True(inspect.GetProperty("properties")[0].GetProperty("required").GetBoolean());
            var generated = Result(await rpc.CallAsync("schema/generate", new
            {
                alias = "cargo", schema = "Cargo", options = new { @namespace = "Rpc.Cargo", layout = "multipleFiles" }
            }));
            Assert.Equal(5, generated.GetProperty("files").GetArrayLength());
            Assert.Contains("namespace Rpc.Cargo;", generated.GetProperty("files")[0].GetProperty("code").GetString());
            Assert.Empty(generated.GetProperty("diagnostics").EnumerateArray());
            var dependent = Result(await rpc.CallAsync("schema/generateDependencies",
                new { abbreviation = "api:cargo:POST:ShipCargo:csharp-service", scope = "response" }));
            Assert.Contains("ShipCargoResponse", dependent.GetProperty("files")[0].GetProperty("code").GetString());
            var dto = "api:cargo:dto:Cargo:model";
            Assert.True(Result(await rpc.CallAsync("abbreviation/validate", new { abbreviation = dto })).GetProperty("valid").GetBoolean());
            var expanded = Result(await rpc.CallAsync("abbreviation/expand", new { abbreviation = dto }));
            Assert.Contains("class Cargo", expanded.GetProperty("files")[0].GetProperty("code").GetString());
            var combined = Result(await rpc.CallAsync("abbreviation/expand",
                new { abbreviation = "api:cargo:POST:ShipCargo:csharp-service:with-dtos" }));
            Assert.Contains("class ApiClient", combined.GetProperty("code").GetString());
            var all = Result(await rpc.CallAsync("schema/generateAll", new { alias = "cargo" }));
            Assert.Contains(all.GetProperty("diagnostics").EnumerateArray(), diagnostic =>
                diagnostic.GetProperty("code").GetString() == "unsupportedSchema");
            Assert.Equal(-32602, ErrorCode(await rpc.CallAsync("schema/list", new { limit = 201 })));
            Assert.Single(folder.EnumerateFiles());
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        await server.AssertShutdownAsync();
        Assert.Empty(await server.Stderr);
    }

    [Fact]
    public async Task ListsSearchesInspectsAndExpandsAcrossLoadedSpecifications()
    {
        await using var server = new ServerProcess();
        var client = server.Client;
        var uninitialized = await client.CallAsync("api/list");
        Assert.Equal("notInitialized", ErrorData(uninitialized));
        Assert.Equal("protocolVersionUnsupported", ErrorData(
            await client.CallAsync("initialize", new { protocolVersion = 99 })));
        var initialized = Result(await client.CallAsync("initialize", new { protocolVersion = 1 }));
        Assert.Equal(1, initialized.GetProperty("protocolVersion").GetInt32());
        Assert.False(initialized.GetProperty("capabilities").GetProperty("remoteLoading").GetBoolean());

        var folder = Directory.CreateTempSubdirectory("apiemmet-rpc-");
        try
        {
            var local = Path.Combine(folder.FullName, "other.yaml");
            await File.WriteAllTextAsync(local, Spec("GetAlertSeverities"));
            var loaded = Result(await client.CallAsync("api/load", new { alias = "Weather", path = SampleSpec }));
            Assert.Equal(27, loaded.GetProperty("api").GetProperty("endpointCount").GetInt32());
            Result(await client.CallAsync("api/load", new { alias = "Other", path = local }));
            Assert.Equal("aliasInUse", ErrorData(await client.CallAsync("api/load", new { alias = "weather", path = local })));
            Assert.Equal(2, Result(await client.CallAsync("api/list")).GetProperty("apis").GetArrayLength());

            var page = Result(await client.CallAsync("endpoint/list", new { alias = "weather", limit = 1 }));
            Assert.Equal(27, page.GetProperty("total").GetInt32());
            Assert.Equal(1, page.GetProperty("nextOffset").GetInt32());
            Assert.Equal(1, page.GetProperty("endpoints").GetArrayLength());
            var search = Result(await client.CallAsync("endpoint/search",
                new { query = "alertsever", method = "GET", alias = "Weather" }));
            Assert.Equal("GetAlertSeverities", search.GetProperty("endpoints")[0]
                .GetProperty("identity").GetProperty("operationId").GetString());

            var inspect = Result(await client.CallAsync("endpoint/inspect",
                new { alias = "Other", method = "HEAD", path = "/status" }));
            var capability = inspect.GetProperty("endpoint").GetProperty("generation");
            Assert.False(capability.GetProperty("supported").GetBoolean());
            Assert.Equal("unsupportedOperation", capability.GetProperty("diagnostics")[0].GetProperty("code").GetString());
            Assert.Equal("generationFailed", ErrorData(await client.CallAsync("abbreviation/expand",
                new { abbreviation = "api:Other:HEAD:CheckStatus:csharp-service" })));

            var ambiguous = Result(await client.CallAsync("abbreviation/validate",
                new { abbreviation = "api:GET:GetAlertSeverities" }));
            Assert.False(ambiguous.GetProperty("valid").GetBoolean());
            Assert.Equal("ambiguousEndpoint", ambiguous.GetProperty("diagnostics")[0].GetProperty("code").GetString());
            Assert.Equal(2, ambiguous.GetProperty("candidates").GetArrayLength());

            var autocomplete = Result(await client.CallAsync("abbreviation/suggest",
                new { query = "GetAlertSever", alias = "Weather", method = "get", template = "csharp-inline" }));
            var suggested = autocomplete.GetProperty("suggestions")[0].GetProperty("abbreviation").GetString();
            Assert.Equal("api:Weather:GET:GetAlertSeverities:csharp-inline", suggested);
            var valid = Result(await client.CallAsync("abbreviation/validate", new { abbreviation = suggested }));
            Assert.True(valid.GetProperty("valid").GetBoolean());
            var expanded = Result(await client.CallAsync("abbreviation/expand", new { abbreviation = suggested }));
            Assert.Contains("SendAsync", expanded.GetProperty("code").GetString());
            Assert.DoesNotContain("public static", expanded.GetProperty("code").GetString());
            Assert.Empty(expanded.GetProperty("diagnostics").EnumerateArray());
            var templates = Result(await client.CallAsync("template/list"));
            Assert.Equal(["csharp-inline", "csharp-service"],
                templates.GetProperty("templates").EnumerateArray().Select(name => name.GetString()));
            Assert.Equal("invalidAbbreviation", ErrorData(await client.CallAsync("abbreviation/expand",
                new { abbreviation = suggested, template = "../outside" })));
            Assert.Equal("remoteDisabled", ErrorData(await client.CallAsync("api/load",
                new { alias = "Remote", url = "https://example.invalid/spec.json" })));
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        await server.AssertShutdownAsync();
        Assert.Empty(await server.Stderr);
    }

    [Fact]
    public async Task ReloadReplacesCachedOperationsAndPreservesThemAfterAFailure()
    {
        await using var server = new ServerProcess();
        var client = server.Client;
        Result(await client.CallAsync("initialize", new { protocolVersion = 1 }));
        var folder = Directory.CreateTempSubdirectory("apiemmet-cache-");
        try
        {
            var path = Path.Combine(folder.FullName, "changing.yaml");
            await File.WriteAllTextAsync(path, Spec("Original"));
            var first = Result(await client.CallAsync("api/load", new { alias = "change", path }));
            Assert.Equal(1, first.GetProperty("api").GetProperty("revision").GetInt64());
            await File.WriteAllTextAsync(path, Spec("Updated"));
            Assert.Equal(1, await SearchCount("Original"));
            Assert.Equal(0, await SearchCount("Updated"));

            var reloaded = Result(await client.CallAsync("api/reload", new { alias = "CHANGE" }));
            Assert.Equal(2, reloaded.GetProperty("api").GetProperty("revision").GetInt64());
            Assert.Equal(0, await SearchCount("Original"));
            Assert.Equal(1, await SearchCount("Updated"));

            await File.WriteAllTextAsync(path, "{ broken");
            Assert.Equal("invalidSpecification", ErrorData(await client.CallAsync("api/reload", new { alias = "change" })));
            Assert.Equal(1, await SearchCount("Updated"));
            Result(await client.CallAsync("api/unload", new { alias = "change" }));
            Assert.Equal("apiNotFound", ErrorData(await client.CallAsync("api/reload", new { alias = "change" })));
            Assert.Equal(0, Result(await client.CallAsync("endpoint/list", new { })).GetProperty("total").GetInt32());
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        await server.AssertShutdownAsync();

        async Task<int> SearchCount(string query) => Result(await client.CallAsync("endpoint/search",
            new { query })).GetProperty("endpoints").GetArrayLength();
    }

    [Fact]
    public async Task MalformedPayloadsAndUnknownMethodsDoNotBreakTheStdioConnection()
    {
        await using var server = new ServerProcess();
        var client = server.Client;
        await client.SendBodyAsync("{");
        Assert.Equal(-32700, ErrorCode(await client.ReceiveAsync()));
        await client.SendBodyAsync("""{"jsonrpc":"2.0","method":"\ud800","id":1}""");
        Assert.Equal(-32700, ErrorCode(await client.ReceiveAsync()));
        await client.WriteAsync([.."Content-Length: 3\r\n\r\n\""u8, 0xff, (byte)'"']);
        Assert.Equal(-32700, ErrorCode(await client.ReceiveAsync()));
        await client.SendBodyAsync("""{"jsonrpc":"2.0","method":123,"id":1}""");
        Assert.Equal(-32600, ErrorCode(await client.ReceiveAsync()));
        await client.SendBodyAsync("""{"jsonrpc":"2.0","method":"initialize","params":[1],"id":"bad"}""");
        var positional = await client.ReceiveAsync();
        Assert.Equal(-32602, ErrorCode(positional));
        Assert.Equal("bad", positional.GetProperty("id").GetString());
        Assert.Equal(-32602, ErrorCode(await client.CallAsync("initialize", new { protocolVersion = new { value = 1 } })));
        Assert.Equal(-32601, ErrorCode(await client.CallAsync("not/a/method")));
        Result(await client.CallAsync("initialize", new { protocolVersion = 1 }, id: "✅"));
        Assert.Equal(-32602, ErrorCode(await client.CallAsync("endpoint/list", new { limit = 0 })));
        await server.AssertShutdownAsync();
        Assert.Empty(await server.Stderr);
    }

    [Fact]
    public async Task EnforcesSizeLimitsAndWritesTransportErrorsOnlyToStderr()
    {
        await using var server = new ServerProcess("--max-message-bytes", "1024", "--max-spec-bytes", "100");
        var client = server.Client;
        Result(await client.CallAsync("initialize", new { protocolVersion = 1 }));
        Assert.Equal("specificationTooLarge", ErrorData(await client.CallAsync("api/load",
            new { alias = "sample", path = SampleSpec })));
        await client.WriteAsync("Content-Length: 1025\r\n\r\n"u8.ToArray());
        Assert.Equal(1, await server.WaitForExitAsync());
        Assert.Contains("oversized RPC frame", await server.Stderr);
        Assert.True(await client.IsAtEndAsync());
    }

    [Fact]
    public async Task SpecificationDiagnosticsKeepPointersWithoutLeakingCredentials()
    {
        await using var server = new ServerProcess();
        var client = server.Client;
        Result(await client.CallAsync("initialize", new { protocolVersion = 1 }));
        var folder = Directory.CreateTempSubdirectory("apiemmet-redaction-");
        try
        {
            var path = Path.Combine(folder.FullName, "redaction.yaml");
            await File.WriteAllTextAsync(path, """
                openapi: 3.1.0
                info: { title: Redaction, version: v1 }
                paths:
                  /items:
                    get:
                      responses:
                        '200':
                          description: OK
                          content:
                            application/json:
                              schema:
                                $ref: 'https://example.invalid/types?access_token=SYNTHETIC_MARKER#/Item'
                """);
            var failure = await client.CallAsync("api/load", new { alias = "redaction", path });
            Assert.Equal("invalidSpecification", ErrorData(failure));
            var diagnostics = failure.GetProperty("error").GetProperty("data").GetProperty("diagnostics");
            Assert.Contains("#/paths/", diagnostics[0].GetProperty("pointer").GetString());
            Assert.DoesNotContain("SYNTHETIC_MARKER", failure.GetRawText());
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        await server.AssertShutdownAsync();
        Assert.Empty(await server.Stderr);
    }

    [Fact]
    public async Task EnforcesRemotePolicyCancellationAndHttpTimeoutWithoutPublishingPartialLoads()
    {
        var received = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pendingAtShutdown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var canceledByShutdown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var http = new HttpClient(new StubHttpHandler(async (request, token) =>
        {
            Assert.Equal("https", request.RequestUri!.Scheme);
            if (request.RequestUri.AbsolutePath == "/redirect")
            {
                return new HttpResponseMessage(HttpStatusCode.Redirect);
            }

            if (request.RequestUri.AbsolutePath == "/ok")
            {
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Spec("Remote")) };
            }

            if (request.RequestUri.AbsolutePath == "/cancel")
            {
                received.TrySetResult();
            }

            if (request.RequestUri.AbsolutePath == "/shutdown")
            {
                using var registration = token.Register(() => canceledByShutdown.TrySetResult());
                pendingAtShutdown.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            }

            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            throw new InvalidOperationException("The test request should be canceled.");
        }));
        var requests = new Pipe();
        var responses = new Pipe();
        using var log = new StringWriter();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var client = new WireClient(requests.Writer.AsStream(), responses.Reader.AsStream(), deadline.Token);
        var host = ServerHost.RunAsync(requests.Reader.AsStream(), responses.Writer.AsStream(), log,
            new ServerOptions(AllowRemote: true, HttpTimeoutSeconds: 2), http);
        try
        {
            Result(await client.CallAsync("initialize", new { protocolVersion = 1 }));
            foreach (var url in new[]
            {
                "http://example.invalid/spec", "https://example.invalid/spec?token=SYNTHETIC_MARKER",
                "https://user:SYNTHETIC_MARKER@example.invalid/spec", "https://example.invalid/spec#fragment"
            })
            {
                var rejected = await client.CallAsync("api/load", new { alias = "blocked", url });
                Assert.Equal("remoteUrlRejected", ErrorData(rejected));
                Assert.DoesNotContain("SYNTHETIC_MARKER", rejected.GetRawText());
            }

            Assert.Equal("redirectRejected", ErrorData(await client.CallAsync("api/load",
                new { alias = "redirected", url = "https://example.invalid/redirect" })));

            var cancel = Contract().GetProperty("cancellation");
            await client.SendBodyAsync(cancel.GetProperty("request").GetRawText());
            await received.Task.WaitAsync(deadline.Token);
            await client.SendBodyAsync(cancel.GetProperty("notification").GetRawText());
            var canceled = await client.ReceiveAsync();
            AssertContract(cancel.GetProperty("response"), canceled);
            Assert.Equal(41, canceled.GetProperty("id").GetInt32());
            Assert.Equal(-32800, ErrorCode(canceled));

            Assert.Equal("downloadTimeout", ErrorData(await client.CallAsync("api/load",
                new { alias = "timeout", url = "https://example.invalid/timeout" })));
            Assert.Empty(Result(await client.CallAsync("api/list")).GetProperty("apis").EnumerateArray());
            Result(await client.CallAsync("api/load", new { alias = "ok", url = "https://example.invalid/ok" }));
            Assert.Single(Result(await client.CallAsync("api/list")).GetProperty("apis").EnumerateArray());
            await client.SendRequestAsync("api/load", new { alias = "shutdown", url = "https://example.invalid/shutdown" }, 42);
            await pendingAtShutdown.Task.WaitAsync(deadline.Token);
            Assert.True(Result(await client.CallAsync("shutdown")).GetProperty("shuttingDown").GetBoolean());
            Assert.Equal(0, await host.WaitAsync(deadline.Token));
            await canceledByShutdown.Task.WaitAsync(deadline.Token);
            Assert.Empty(log.ToString());
        }
        finally
        {
            await requests.Writer.CompleteAsync();
            await responses.Reader.CompleteAsync();
        }
    }

    private static string Spec(string operationId) => $$"""
        openapi: 3.1.0
        info: { title: Another API, version: v1 }
        paths:
          /alerts:
            get:
              operationId: {{operationId}}
              responses:
                '200':
                  description: OK
                  content:
                    application/json:
                      schema: { type: string }
          /status:
            head:
              operationId: CheckStatus
              responses:
                '204': { description: Up }
        """;

    private static JsonElement Result(JsonElement response)
    {
        Assert.True(response.TryGetProperty("result", out var result), response.GetRawText());
        return result;
    }

    private static int ErrorCode(JsonElement response) => response.GetProperty("error").GetProperty("code").GetInt32();

    private static string? ErrorData(JsonElement response) =>
        response.GetProperty("error").GetProperty("data").GetProperty("code").GetString();

    private sealed class ServerProcess : IAsyncDisposable
    {
        private readonly Process _process;
        private readonly CancellationTokenSource _deadline = new(TimeSpan.FromSeconds(60));

        public ServerProcess(params string[] arguments)
        {
            var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
            {
                WorkingDirectory = AppContext.BaseDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "ApiEmmet.Server.dll"));
            foreach (var argument in arguments)
            {
                start.ArgumentList.Add(argument);
            }

            _process = Process.Start(start) ?? throw new InvalidOperationException("Could not start the API Emmet server.");
            Client = new(_process.StandardInput.BaseStream, _process.StandardOutput.BaseStream, _deadline.Token);
            Stderr = _process.StandardError.ReadToEndAsync();
        }

        public void CloseInput() => _process.StandardInput.Close();
        public WireClient Client { get; }
        public Task<string> Stderr { get; }

        public async Task AssertShutdownAsync()
        {
            Assert.True(Result(await Client.CallAsync("shutdown")).GetProperty("shuttingDown").GetBoolean());
            Assert.Equal(0, await WaitForExitAsync());
            Assert.True(await Client.IsAtEndAsync());
        }

        public async Task<int> WaitForExitAsync()
        {
            await _process.WaitForExitAsync(_deadline.Token);
            return _process.ExitCode;
        }

        public async ValueTask DisposeAsync()
        {
            if (!_process.HasExited)
            {
                _process.Kill();
                await _process.WaitForExitAsync();
            }

            _process.Dispose();
            _deadline.Dispose();
        }
    }

    private sealed class WireClient(Stream output, Stream input, CancellationToken token)
    {
        private int _id;

        public async Task<JsonElement> CallAsync(string method, object? parameters = null, object? id = null)
        {
            id ??= ++_id;
            await SendRequestAsync(method, parameters, id);
            var response = await ReceiveAsync();
            var returnedId = response.GetProperty("id");
            if (id is string text)
            {
                Assert.Equal(text, returnedId.GetString());
            }
            else
            {
                Assert.Equal(Convert.ToInt64(id, CultureInfo.InvariantCulture), returnedId.GetInt64());
            }
            return response;
        }

        public Task SendRequestAsync(string method, object? parameters, object id)
        {
            var request = Envelope(method, parameters);
            request["id"] = id;
            return SendBodyAsync(JsonSerializer.Serialize(request));
        }

        public async Task SendBodyAsync(string json)
        {
            var body = Encoding.UTF8.GetBytes(json);
            var header = Encoding.ASCII.GetBytes(FormattableString.Invariant($"Content-Length: {body.Length}\r\n\r\n"));
            await WriteAsync([..header, ..body]);
        }

        public async Task WriteAsync(byte[] bytes)
        {
            await output.WriteAsync(bytes, token);
            await output.FlushAsync(token);
        }

        public async Task<JsonElement> ReceiveAsync()
        {
            var header = new StringBuilder();
            byte[] next = new byte[1];
            while (!header.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
            {
                Assert.Equal(1, await input.ReadAsync(next, token));
                header.Append((char)next[0]);
                Assert.True(header.Length <= 4096, "Truncated or non-protocol output.");
            }

            var length = header.ToString().Split("\r\n").Single(line => line.StartsWith("Content-Length: "));
            var body = new byte[int.Parse(length["Content-Length: ".Length..], CultureInfo.InvariantCulture)];
            await input.ReadExactlyAsync(body, token);
            using var message = JsonDocument.Parse(body);
            Assert.Equal("2.0", message.RootElement.GetProperty("jsonrpc").GetString());
            return message.RootElement.Clone();
        }

        public async Task<bool> IsAtEndAsync() => await input.ReadAsync(new byte[1], token) == 0;

        private static Dictionary<string, object> Envelope(string method, object? parameters)
        {
            var request = new Dictionary<string, object> { ["jsonrpc"] = "2.0", ["method"] = method };
            if (parameters is not null)
            {
                request["params"] = parameters;
            }

            return request;
        }
    }

    private sealed class StubHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }
}
