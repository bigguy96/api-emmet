using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.Generation;
using ApiEmmet.Core.OpenApi;
using Provider = System.Func<System.Uri, string, System.Collections.Generic.IReadOnlyList<string>,
    System.Threading.CancellationToken, System.Threading.Tasks.ValueTask<(string? Value, string? Password)>>;

namespace ApiEmmet.UnitTests;

public sealed class AuthenticationGenerationTests
{
    internal static readonly string Fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Authentication.yaml");
    private static readonly Uri Address = new("https://example.invalid/api/");
    private static readonly CSharpGenerationOptions Credentials = new(CSharpAuthenticationMode.CredentialProvider);
    private static readonly CSharpCodeGenerator Generator = new();
    private const string Models = """
        public sealed record Document(string Title);
        """;

    [Fact]
    public async Task ResolvesInheritanceOverridesAlternativesAndFlowMetadata()
    {
        var specification = await ReadAsync();
        var publish = Match(specification, "Publish");
        Assert.Equal("opaque", AuthenticationResolver.Schemes(specification).Single(scheme => scheme.Id == "bearer").BearerFormat);
        Assert.DoesNotContain("SYNTHETIC_", publish.Operation.Summary);
        var correlation = Assert.Single(publish.Operation.Parameters, parameter =>
            parameter.Name.Equals("x-correlation-id", StringComparison.OrdinalIgnoreCase));
        Assert.True(correlation.Required);
        Assert.Equal("x-correlation-id", correlation.Name);
        Assert.DoesNotContain(publish.Operation.Parameters, parameter =>
            parameter.Name is "AUTHORIZATION" or "Accept" or "Content-Type");
        Assert.Equal("bearer", Assert.Single(Assert.Single(AuthenticationResolver.Resolve(Match(specification, "Inherited")))
            .Requirements).Scheme.Id);
        Assert.Empty(AuthenticationResolver.Resolve(Match(specification, "NoSecurity")));
        Assert.True(Assert.Single(AuthenticationResolver.Resolve(Match(specification, "ExplicitAnonymous"))).Anonymous);
        var alternatives = AuthenticationResolver.Resolve(publish);
        Assert.Equal([0, 1, 2], alternatives.Select(choice => choice.Index));
        Assert.Equal(5, alternatives[0].Requirements.Count);
        Assert.True(alternatives[2].Anonymous);
        var oauth = Assert.Single(Assert.Single(AuthenticationResolver.Resolve(Match(specification, "ReadOAuth"))).Requirements);
        Assert.Equal(["documents.read"], oauth.Scopes);
        Assert.Equal(["authorizationCode", "clientCredentials", "implicit", "password"], oauth.Scheme.Flows.Select(flow => flow.Kind));
        Assert.Equal("https://identity.example.invalid/token", oauth.Scheme.Flows[0].TokenUrl!.AbsoluteUri);
        Assert.Equal("https://identity.example.invalid/discover",
            specification.SecuritySchemes["oidc"].OpenIdConnectUrl!.AbsoluteUri);

        Assert.Contains("zero-based", Assert.Single((await Generator.GenerateAsync(publish, options: Credentials)).Diagnostics).Message);
        var anonymous = Code(await Generator.GenerateAsync(publish, options: Credentials with { AuthenticationAlternative = 2 }));
        Assert.DoesNotContain("getCredential", anonymous);
        Assert.DoesNotContain("authenticate", anonymous);
        var external = Code(await Generator.GenerateAsync(publish, options: new(CSharpAuthenticationMode.HttpClientHandler)));
        Assert.DoesNotContain("getCredential", external);
        Assert.DoesNotContain("authenticate", external);
        Assert.Contains("x-correlation-id", external);
    }

    [Fact]
    public async Task FormatsHeadersAndAllCredentialLocationsOnTheSameRequest()
    {
        var publish = Match(await ReadAsync(), "Publish");
        var options = Credentials with { AuthenticationAlternative = 0, CredentialProviderName = "lookupCredential" };
        var method = Code(await Generator.GenerateAsync(publish, options: options));
        var inline = Code(await Generator.GenerateAsync(publish, "csharp-inline", options));
        Assert.Contains("AllowAutoRedirect = false", method);
        Assert.Contains("UseCookies = false", method);
        Assert.Contains("Query credentials can appear in logs", method);
        Assert.Contains("bool? xTrace = true", method);
        Assert.DoesNotContain("SYNTHETIC_", method);
        var signature = method[..method.IndexOf("\n{", StringComparison.Ordinal)].Replace("PublishAsync(", "InlineAsync(");
        using var compiled = CompileWithMock(method + "\n" + signature + "\n{\n" + inline + "\nreturn result;\n}", Models);
        using var handler = new Capture(request =>
        {
            Assert.Equal(Address.Host, request.RequestUri!.Host);
            Assert.Equal("/api/records", request.RequestUri!.AbsolutePath);
            Assert.Equal("?locale=en%20CA&registry%20key=key%20%2F%3F%2B", request.RequestUri.Query);
            Assert.Equal("Bearer opaque-token_1", request.Headers.Authorization!.ToString());
            Assert.Equal("synthetic-header", Assert.Single(request.Headers.GetValues("X-Registry-Key")));
            var cookies = Assert.Single(request.Headers.GetValues("Cookie"));
            Assert.Contains("registry_session=a%3Bb%3Dc%20d", cookies);
            Assert.Contains("second_session=e%2Ff", cookies);
            Assert.Equal("trace-123", Assert.Single(request.Headers.GetValues("X-Correlation-Id")));
            Assert.Equal("true", Assert.Single(request.Headers.GetValues("X-Trace")));
            Assert.Equal("\"version-1\"", Assert.Single(request.Headers.GetValues("If-Match")));
            Assert.Equal("Tue, 10 Nov 2026 10:00:00 GMT", Assert.Single(request.Headers.GetValues("If-Modified-Since")));
            Assert.Equal("1.5,2.75", Assert.Single(request.Headers.GetValues("X-Scales")));
            Assert.Equal("ascending=true,limit=2", Assert.Single(request.Headers.GetValues("X-Options")));
            Assert.Equal("ascending,true,limit,2", Assert.Single(request.Headers.GetValues("X-Compact")));
            Assert.False(request.Headers.Contains("X-Nullable"));
            Assert.DoesNotContain(request.Headers, header => header.Key.Equals("Content-Language", StringComparison.OrdinalIgnoreCase));
            Assert.Equal("en-CA", Assert.Single(request.Content!.Headers.ContentLanguage));
            Assert.Equal("application/json", request.Content.Headers.ContentType!.MediaType);
            return new(HttpStatusCode.Created) { Content = new StringContent("""{"title":"result"}""", Encoding.UTF8, "application/json") };
        });
        SetTransport(compiled, handler);
        Provider provider = (uri, id, scopes, _) =>
        {
            Assert.Equal(Address, uri);
            Assert.Empty(scopes);
            return new((id switch
            {
                "bearer" => "opaque-token_1", "headerKey" => "synthetic-header", "queryKey" => "key /?+",
                "cookieKey" => "a;b=c d", "secondCookie" => "e/f", _ => throw new InvalidOperationException()
            }, null));
        };
        var values = Arguments(compiled);
        values["lookupCredential"] = provider;
        values["locale"] = "en CA";
        values["ifMatch"] = "\"version-1\"";
        values["ifModifiedSince"] = new DateTimeOffset(2026, 11, 10, 12, 0, 0, TimeSpan.FromHours(2));
        values["contentLanguage"] = "en-CA";
        values["xScales"] = new[] { 1.5, 2.75 };
        values["xOptions"] = values["xCompact"] = new Dictionary<string, object?> { ["limit"] = 2, ["ascending"] = true };
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new("fr-FR");
            await Invoke(compiled, "PublishAsync", values);
            await Invoke(compiled, "InlineAsync", values);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }

        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task EncodesBasicAuthAndRejectsInjectionOrMissingCredentialsBeforeSending()
    {
        var publish = Match(await ReadAsync(), "Publish");
        var code = Code(await Generator.GenerateAsync(publish, options: Credentials with { AuthenticationAlternative = 1 }));
        using var compiled = CompileWithMock(code, Models);
        using var handler = new Capture(request =>
        {
            Assert.Equal("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("synthetic-user:synthetic-pass")),
                request.Headers.Authorization!.ToString());
            Assert.False(request.Headers.Contains("X-Registry-Key"));
            return new(HttpStatusCode.Found)
            {
                Headers = { Location = new("https://redirect.example.invalid/") }, ReasonPhrase = "SYNTHETIC_REDIRECT_SECRET"
            };
        });
        SetTransport(compiled, handler);
        var values = Arguments(compiled);
        values["getCredential"] = (Provider)((_, id, _, _) =>
        {
            Assert.Equal("basic", id);
            return new(("synthetic-user", "synthetic-pass"));
        });
        var redirect = await Assert.ThrowsAsync<HttpRequestException>(() => Invoke(compiled, "PublishAsync", values));
        Assert.Equal(HttpStatusCode.Found, redirect.StatusCode);
        Assert.DoesNotContain("SYNTHETIC_REDIRECT_SECRET", redirect.ToString());
        Assert.Equal(1, handler.RequestCount);

        values["xCorrelationId"] = "synthetic-header\r\nInjected: SYNTHETIC_INJECTION";
        var header = await Assert.ThrowsAsync<ArgumentException>(() => Invoke(compiled, "PublishAsync", values));
        Assert.DoesNotContain("SYNTHETIC_INJECTION", header.ToString());
        values["xCorrelationId"] = "trace-123";
        values["getCredential"] = (Provider)((_, _, _, _) => new((null, null)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Invoke(compiled, "PublishAsync", values));
        values["getCredential"] = (Provider)((_, _, _, _) => new(("user\r\nSYNTHETIC_INJECTION", "password")));
        var invalidCredential = await Assert.ThrowsAsync<InvalidOperationException>(() => Invoke(compiled, "PublishAsync", values));
        Assert.DoesNotContain("SYNTHETIC_INJECTION", invalidCredential.ToString());
        values["getCredential"] = (Provider)((_, _, _, _) => throw new InvalidOperationException("SYNTHETIC_PROVIDER_SECRET"));
        var provider = await Assert.ThrowsAsync<InvalidOperationException>(() => Invoke(compiled, "PublishAsync", values));
        Assert.DoesNotContain("SYNTHETIC_PROVIDER_SECRET", provider.ToString());
        values["apiBaseAddress"] = new Uri("http://example.invalid/");
        await Assert.ThrowsAsync<ArgumentException>(() => Invoke(compiled, "PublishAsync", values));
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task PropagatesOAuthAndOidcScopesAndKeepsParallelTokensSeparate()
    {
        var specification = await ReadAsync();
        var source = string.Join("\n", await Task.WhenAll(new[] { "ReadOAuth", "ReadOidc" }.Select(async id =>
            Code(await Generator.GenerateAsync(Match(specification, id), options: Credentials)))));
        using var compiled = CompileWithMock(source);
        var tokens = new ConcurrentBag<string>();
        using var transport = new Capture(request =>
        {
            var token = request.Headers.Authorization!.Parameter!;
            var index = int.Parse(token.AsSpan("token-".Length), CultureInfo.InvariantCulture);
            Assert.Equal(index % 2 == 0 ? "/api/oauth" : "/api/oidc", request.RequestUri!.AbsolutePath);
            tokens.Add(token);
            return new(HttpStatusCode.NoContent);
        });
        SetTransport(compiled, transport);
        Task Send(string id, string scheme, string scope, string token) => Invoke(compiled, id + "Async", new()
        {
            ["apiBaseAddress"] = Address,
            ["getCredential"] = (Provider)(async (_, actual, scopes, cancellationToken) =>
            {
                Assert.Equal(scheme, actual);
                Assert.Equal([scope], scopes);
                await Task.Yield();
                cancellationToken.ThrowIfCancellationRequested();
                return (token, null);
            })
        });
        await Task.WhenAll(Enumerable.Range(0, 10).Select(index => index % 2 == 0
            ? Send("ReadOAuth", "oauth", "documents.read", $"token-{index}")
            : Send("ReadOidc", "oidc", "openid", $"token-{index}")));
        Assert.Equal(10, tokens.Distinct().Count());

        using var cancel = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = Invoke(compiled, "ReadOAuthAsync", new()
        {
            ["apiBaseAddress"] = Address, ["cancellationToken"] = cancel.Token,
            ["getCredential"] = (Provider)(async (_, _, _, token) =>
            {
                entered.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return ("never", null);
            })
        });
        await entered.Task;
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Equal(10, transport.RequestCount);
    }

    [Fact]
    public async Task ReportsUnsupportedHeadersAndCredentialCollisionsAndCompilesCombinedDtos()
    {
        var specification = await ReadAsync();
        foreach (var (id, message) in new[]
        {
            ("HeaderCollision", "conflicts"), ("DoubleAuthorization", "conflicts"), ("Digest", "unsupported"),
            ("Restricted", "safe request"), ("UnsupportedHeader", "simple-style")
        })
        {
            Assert.Contains(message, Assert.Single((await Generator.GenerateAsync(Match(specification, id),
                options: Credentials)).Diagnostics).Message);
        }

        var omitted = Code(await Generator.GenerateAsync(Match(specification, "HeaderCollision"),
            options: Credentials with { IncludeOptionalHeaders = false }));
        Assert.DoesNotContain("string? xRegistryKey", omitted);
        using var single = CSharpCodeGeneratorTests.Compile(omitted);
        var combined = await new CSharpDtoGenerator().GenerateMethodAsync(Match(specification, "Publish"),
            methodOptions: Credentials with { AuthenticationAlternative = 0, IncludeOptionalHeaders = false });
        Assert.True(combined.Success, string.Join("\n", combined.Diagnostics));
        Assert.DoesNotContain("If-Match", Assert.Single(combined.Files).Code);
        using var generated = CSharpCodeGeneratorTests.CompileDocuments(combined.Files.Select(file => file.Code));
    }

    [Fact]
    public async Task RejectsCaseInsensitiveDuplicatesUnsafeNamesAndUnknownSchemeReferences()
    {
        var source = await File.ReadAllTextAsync(Fixture);
        foreach (var (replacement, error) in new[]
        {
            ("- { in: header, name: x-correlation-id, schema: { type: string } }\n      - { in: header, name: X-Trace", "Duplicate Header"),
            ("- { in: header, name: 'X Invalid', schema: { type: string } }\n      - { in: header, name: X-Trace", "HTTP token"),
            ("- { in: header, name: X-Trace", "undefined scheme")
        })
        {
            var invalid = source.Replace("- { in: header, name: X-Trace", replacement, StringComparison.Ordinal);
            if (error == "undefined scheme")
            {
                invalid = invalid.Replace("- bearer: []", "- missing: []", StringComparison.Ordinal);
            }
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(invalid));
            var result = await new OpenApiParser().ParseAsync(stream);
            Assert.False(result.Success);
            Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Message.Contains(error, StringComparison.OrdinalIgnoreCase));
        }
    }

    private static async Task<OpenApiSpecification> ReadAsync()
    {
        var result = await new OpenApiParser().ParseFileAsync(Fixture);
        Assert.True(result.Success, string.Join("\n", result.Diagnostics));
        return result.Specification!;
    }

    private static EndpointMatch Match(OpenApiSpecification specification, string id) =>
        new(new("registry", specification), specification.Operations.Single(operation => operation.OperationId == id));

    private static string Code(CodeGenerationResult result)
    {
        Assert.True(result.Success, string.Join("\n", result.Diagnostics));
        return result.Code!;
    }

    private static CSharpCodeGeneratorTests.CompiledCode CompileWithMock(string compiled, string models = "")
    {
        const string pattern = @"new global::System.Net.Http.SocketsHttpHandler\s*\{\s*AllowAutoRedirect = false,\s*UseCookies = false,\s*UseProxy = false\s*\}";
        Assert.Matches(pattern, compiled);
        var isolatedTransport = Regex.Replace(compiled, pattern, "TestTransport, disposeHandler: false");
        return CSharpCodeGeneratorTests.Compile("""
            public static HttpMessageHandler TestTransport { get; set; } = null!;
            """ + "\n" + isolatedTransport, models);
    }

    private static void SetTransport(CSharpCodeGeneratorTests.CompiledCode compiled, HttpMessageHandler transport) =>
        compiled.Assembly.GetType("GeneratedClient")!.GetProperty("TestTransport")!.SetValue(null, transport);

    private static Dictionary<string, object?> Arguments(CSharpCodeGeneratorTests.CompiledCode compiled) => new()
    {
        ["apiBaseAddress"] = Address, ["xCorrelationId"] = "trace-123", ["body"] =
            Activator.CreateInstance(compiled.Assembly.GetType("Document")!, "request")
    };

    private static async Task Invoke(CSharpCodeGeneratorTests.CompiledCode compiled, string name, Dictionary<string, object?> values)
    {
        var method = compiled.Assembly.GetType("GeneratedClient")!.GetMethod(name)!;
        var arguments = method.GetParameters().Select(parameter =>
            values.TryGetValue(parameter.Name!, out var value) ? value : parameter.DefaultValue).ToArray();
        try
        {
            await (Task)method.Invoke(null, arguments)!;
        }
        catch (TargetInvocationException exception) when (exception.InnerException is { } cause)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(cause);
        }
    }

    private sealed class Capture(Func<HttpRequestMessage, HttpResponseMessage> send) : HttpMessageHandler
    {
        private int _requests;
        public int RequestCount => Volatile.Read(ref _requests);
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _requests);
            return Task.FromResult(send(request));
        }
    }
}
