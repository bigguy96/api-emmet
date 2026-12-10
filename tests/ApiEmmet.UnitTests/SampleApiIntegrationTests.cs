using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApiEmmet.Cli;
using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.Generation;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.UnitTests;

public sealed class SampleApiIntegrationTests
{
    [Fact]
    public async Task ValidatesLiveContractAndCompilesBothTemplatesForEveryOperation()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var token = timeout.Token;
        var start = SampleStartInfo();
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start SampleApi.");
        var standardError = process.StandardError.ReadToEndAsync();
        Task<string>? standardOutput = null;
        try
        {
            var address = await ReadAddressAsync(process, standardError, token);
            // Drain the remainder of the host output while the tests make requests.
            standardOutput = process.StandardOutput.ReadToEndAsync();
            using var client = new HttpClient { BaseAddress = address };
            var source = new Uri(address, "openapi/v1.json");
            using var openApi = JsonDocument.Parse(await client.GetStringAsync(source, token));
            CheckSubscriptionMetadata(openApi.RootElement);

            var parser = new OpenApiParser(client);
            var parsed = await parser.ParseUrlAsync(source, token);
            Assert.True(parsed.Success, string.Join("\n", parsed.Diagnostics));
            var specification = parsed.Specification!;
            Assert.Equal(27, specification.Operations.Count);
            Assert.Equal(25, specification.Operations.Select(operation => operation.Path).Distinct().Count());
            var baseline = await parser.ParseFileAsync(
                Path.Combine(AppContext.BaseDirectory, "Fixtures", "SampleApi.openapi.json"), token);
            Assert.NotNull(baseline.Specification);
            Assert.Equal(Inventory(baseline.Specification), Inventory(specification));

            using var cliOutput = new StringWriter();
            using var cliError = new StringWriter();
            var cli = new CliApplication(parser, cliOutput, cliError);
            Assert.Equal(0, await cli.RunAsync(["list", "--spec", source.ToString()], token));
            Assert.Contains("(27 operations)", cliOutput.ToString());
            Assert.Empty(cliError.ToString());

            using var generated = await CompileLiveOperationsAsync(specification, token);
            await CheckSubscriptionRequestsAsync(client, generated, token);
            await CompileAutomaticDtosAsync(specification, token);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill();
                await process.WaitForExitAsync();
            }

            await standardError;
            if (standardOutput is not null)
            {
                await standardOutput;
            }
        }
    }

    internal static ProcessStartInfo SampleStartInfo()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "SampleApi");
        var application = Path.Combine(directory, "SampleApi.dll");
        Assert.True(File.Exists(application), $"SampleApi output was not staged at {application}.");
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in new[] { application, "--environment", "Development", "--urls", "http://127.0.0.1:0" })
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment["Logging__EventLog__LogLevel__Default"] = "None";
        return start;
    }

    internal static async Task<Uri> ReadAddressAsync(
        Process process, Task<string> standardError, CancellationToken token)
    {
        const string prefix = "Now listening on: ";
        while (await process.StandardOutput.ReadLineAsync(token) is { } line)
        {
            var start = line.IndexOf(prefix, StringComparison.Ordinal);
            if (start >= 0)
            {
                return new Uri(line[(start + prefix.Length)..].Trim());
            }
        }

        throw new InvalidOperationException($"SampleApi exited during startup. {await standardError}");
    }

    private static void CheckSubscriptionMetadata(JsonElement document)
    {
        var preferences = document.GetProperty("components").GetProperty("schemas")
            .GetProperty("UpdateSubscriptionPreferencesRequest");
        Assert.False(preferences.TryGetProperty("required", out var required) && required.GetArrayLength() > 0);
        foreach (var property in new[] { "dailyForecasts", "severeWeatherAlerts" })
        {
            var types = preferences.GetProperty("properties").GetProperty(property).GetProperty("type")
                .EnumerateArray().Select(type => type.GetString()).ToArray();
            Assert.Contains("null", types);
            Assert.Contains("boolean", types);
        }

        var location = document.GetProperty("paths").GetProperty("/api/subscriptions").GetProperty("post")
            .GetProperty("responses").GetProperty("201").GetProperty("headers").GetProperty("Location");
        Assert.True(location.GetProperty("required").GetBoolean());
        Assert.Equal("string", location.GetProperty("schema").GetProperty("type").GetString());
        Assert.Equal("uri-reference", location.GetProperty("schema").GetProperty("format").GetString());
    }

    private static string[] Inventory(OpenApiSpecification document) => document.Operations
        .Select(operation => $"{operation.Method} {operation.Path} {operation.OperationId}")
        .Order(StringComparer.Ordinal).ToArray();

    private static async Task CompileAutomaticDtosAsync(OpenApiSpecification specification, CancellationToken token)
    {
        var api = new NamedApiSpecification("Sample", specification);
        var generator = new CSharpDtoGenerator();
        List<string> sources = [];
        foreach (var operation in specification.Operations)
        {
            var result = await generator.GenerateMethodAsync(new(api, operation),
                new($"LiveSample.Operation{sources.Count}"), cancellationToken: token);
            Assert.True(result.Success, $"{operation.Method} {operation.Path}\n{string.Join("\n", result.Diagnostics)}");
            sources.Add(Assert.Single(result.Files).Code);
        }

        using var compiled = CSharpCodeGeneratorTests.CompileDocuments(sources);
        Assert.Equal(27, compiled.Assembly.GetTypes().Count(type => type.Name == "ApiClient"));
    }

    private static async Task<CSharpCodeGeneratorTests.CompiledCode> CompileLiveOperationsAsync(
        OpenApiSpecification specification, CancellationToken token)
    {
        var generator = new CSharpCodeGenerator();
        var resolver = new EndpointResolver([new("Sample", specification)]);
        List<string> serviceMethods = [];
        List<string> inlineMethods = [];
        foreach (var operation in specification.Operations)
        {
            var match = resolver.Resolve(new(operation.Method, new EndpointSelector.OperationId(operation.OperationId!))).Match;
            Assert.NotNull(match);
            var service = CSharpCodeGeneratorTests.RequireCode(await generator.GenerateAsync(match, cancellationToken: token));
            var inline = CSharpCodeGeneratorTests.RequireCode(await generator.GenerateAsync(match, "csharp-inline", cancellationToken: token));
            serviceMethods.Add(service);
            var signature = service[..service.IndexOf("\n{", StringComparison.Ordinal)].TrimEnd();
            var returnResult = service.Contains("return result;", StringComparison.Ordinal) ? "return result;" : "";
            inlineMethods.Add($"{signature}\n{{\n{inline}\n{returnResult}\n}}");
        }

        Assert.Equal(27, serviceMethods.Count);
        Assert.Equal(27, inlineMethods.Count);
        var dtoAndInline = $"{CSharpCodeGeneratorTests.SampleDtos}\npublic static class InlineClient\n{{\n{string.Join("\n", inlineMethods)}\n}}";
        return CSharpCodeGeneratorTests.Compile(string.Join("\n", serviceMethods), dtoAndInline);
    }

    private static async Task CheckSubscriptionRequestsAsync(
        HttpClient client, CSharpCodeGeneratorTests.CompiledCode generated, CancellationToken token)
    {
        using var created = await client.PostAsJsonAsync("api/subscriptions",
            new { name = "live-contract-test", locationId = "toronto" }, token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.NotNull(created.Headers.Location);
        using var createdBody = JsonDocument.Parse(await created.Content.ReadAsStringAsync(token));
        var id = createdBody.RootElement.GetProperty("id").GetInt32();
        Assert.Equal($"/api/subscriptions/{id}", new Uri(client.BaseAddress!, created.Headers.Location).AbsolutePath);

        // Omit the second nullable property entirely.
        using var patched = await client.PatchAsJsonAsync($"api/subscriptions/{id}/preferences",
            new { dailyForecasts = false }, token);
        Assert.Equal(HttpStatusCode.OK, patched.StatusCode);
        using var updated = JsonDocument.Parse(await patched.Content.ReadAsStringAsync(token));
        var preferences = updated.RootElement.GetProperty("preferences");
        Assert.False(preferences.GetProperty("dailyForecasts").GetBoolean());
        Assert.True(preferences.GetProperty("severeWeatherAlerts").GetBoolean());

        var subscription = await generated.InvokeAsync("GetSubscriptionAsync", client, id, token);
        Assert.NotNull(subscription);
        Assert.Equal(id, subscription.GetType().GetProperty("Id")!.GetValue(subscription));
        await generated.InvokeAsync("DeleteSubscriptionAsync", client, id, token);
        using var removed = await client.GetAsync($"api/subscriptions/{id}", token);
        Assert.Equal(HttpStatusCode.NotFound, removed.StatusCode);
    }
}
