using System.Net;
using System.Text;
using ApiEmmet.Cli;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.UnitTests;

public sealed class CliApplicationTests
{
    private static readonly string Sample = Path.Combine(AppContext.BaseDirectory, "Fixtures", "SampleApi.openapi.json");

    [Theory]
    [InlineData("validate", "--template-dir")]
    [InlineData("list", "--profile")]
    [InlineData("reload", "--output-dir")]
    public async Task RejectsIgnoredPackOptions(string action, string option)
    {
        var result = await RunAsync(["templates", action, option, "missing"]);
        Assert.Equal(2, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.Contains("--pack-dir", result.Error);
    }

    [Fact]
    public async Task SelectsLegacyAndScaffoldsWithoutOverwrite()
    {
        var profile = await RunAsync(["profiles", "inspect", "csharp-net472"]);
        Assert.Contains("Newtonsoft.Json", profile.Output);
        var parent = Directory.CreateTempSubdirectory();
        try
        {
            var root = Path.Combine(parent.FullName, "team");
            string[] scaffold = ["templates", "scaffold", "team", "--output-dir", root, "--profile", "csharp-net472"];
            Assert.Equal(0, (await RunAsync(scaffold)).ExitCode);
            Assert.NotEqual(0, (await RunAsync(scaffold)).ExitCode);
            Assert.Equal(0, (await RunAsync(["templates", "validate", "--pack-dir", root])).ExitCode);
            var result = await RunAsync(["expand", "--spec", Sample, "api:GET:GetAlertSeverities",
                "--profile", "csharp-net472", "--pack", "team", "--pack-dir", root]);
            Assert.Equal(0, result.ExitCode);
            Assert.Contains("Newtonsoft.Json", result.Output);
        }
        finally { parent.Delete(true); }
    }

    [Fact]
    public async Task InspectsFileFieldsAndGeneratesTransferSupportWithDtos()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Compatibility", "imaging.yaml");
        var inspected = await RunAsync(["inspect", "--spec", path, "post", "upload-scan"]);
        Assert.Equal(0, inspected.ExitCode);
        Assert.Contains("multipart/form-data", inspected.Output);
        Assert.Contains("file  file (optional)", inspected.Output);
        var generated = await RunAsync(["expand", "--spec", path, "api:POST:upload-scan", "--with-dtos",
            "--request-media", "multipart/form-data", "--file-input-name", "ScanInput"]);
        Assert.Equal(0, generated.ExitCode);
        Assert.Contains("record ScanInput", generated.Output);
        Assert.Contains("MultipartFormDataContent", generated.Output);
        var invalid = await RunAsync(["expand", "--spec", path, "api:GET:download_scan", "--response-media", "application/json"]);
        Assert.Equal(1, invalid.ExitCode);
        Assert.Contains("media type is not declared", invalid.Error);
    }

    [Fact]
    public async Task DisplaysAuthMetadataAndGeneratesHeadersWithAnExplicitAlternative()
    {
        var path = AuthenticationGenerationTests.Fixture;
        var schemes = await RunAsync(["security", "--spec", path]);
        Assert.Equal(0, schemes.ExitCode);
        Assert.Contains("authorizationCode", schemes.Output);
        Assert.Contains("documents.read", schemes.Output);
        Assert.Contains("CredentialProvider", schemes.Output);
        Assert.DoesNotContain("SYNTHETIC_", schemes.Output);
        var inspected = await RunAsync(["inspect", "--spec", path, "POST", "Publish"]);
        Assert.Equal(0, inspected.ExitCode);
        Assert.Contains("Alternative 2", inspected.Output);
        Assert.Contains("x-correlation-id (required)", inspected.Output);
        Assert.DoesNotContain("SYNTHETIC_", inspected.Output);
        var generated = await RunAsync(["expand", "--spec", path, "api:POST:Publish", "--with-dtos",
            "--auth", "CredentialProvider", "--auth-alternative", "0", "--credential-provider", "lookup", "--omit-optional-headers"]);
        Assert.Equal(0, generated.ExitCode);
        Assert.Contains("class Document", generated.Output);
        Assert.Contains("await lookup(", generated.Output);
        Assert.Contains("x-correlation-id", generated.Output);
        Assert.DoesNotContain("X-Trace", generated.Output);
        Assert.DoesNotContain("SYNTHETIC_", generated.Output);
        var ambiguous = await RunAsync(["expand", "--spec", path, "api:POST:Publish", "--auth", "CredentialProvider"]);
        Assert.Equal(1, ambiguous.ExitCode);
        Assert.Contains("zero-based", ambiguous.Error);
    }

    [Fact]
    public async Task DiscoversAndGeneratesSchemasAndRequiresOptInToOverwrite()
    {
        var folder = Directory.CreateTempSubdirectory("api-emmet dto ");
        try
        {
            var spec = Path.Combine(folder.FullName, "cargo spec.yaml");
            await File.WriteAllTextAsync(spec, DtoGeneratorTests.Document);
            var list = await RunAsync(["schema-list", "-s", spec]);
            Assert.Equal(0, list.ExitCode);
            Assert.Contains("Cargo", list.Output);
            var inspected = await RunAsync(["schema-inspect", "-s", spec, "CargoBase"]);
            Assert.Equal(0, inspected.ExitCode);
            Assert.Contains("kind  String  required", inspected.Output);
            var output = Path.Combine(folder.FullName, "generated");
            var command = new[] { "dto", "Cargo", "-s", spec, "--output-dir", output, "--layout",
                "multiplefiles", "--namespace", "Cargo.Client", "--suffix", "Dto" };
            Assert.Equal(0, (await RunAsync(command)).ExitCode);
            var path = Path.Combine(output, "CargoDto.cs");
            var generated = await File.ReadAllTextAsync(path);
            Assert.Contains("namespace Cargo.Client;", generated);
            await File.WriteAllTextAsync(path, "original");
            Assert.Equal(1, (await RunAsync(command)).ExitCode);
            Assert.Equal("original", await File.ReadAllTextAsync(path));
            Assert.Equal(0, (await RunAsync([.. command, "--overwrite"])).ExitCode);
            Assert.Equal(generated, await File.ReadAllTextAsync(path));
            var combined = await RunAsync(["expand", "-s", spec, "api:POST:ShipCargo", "--with-dtos"]);
            Assert.Equal(0, combined.ExitCode);
            Assert.Contains("class ApiClient", combined.Output);
            Assert.Contains("class Cargo", combined.Output);
            var response = await RunAsync(["dto-dependencies", "-s", spec, "POST", "ShipCargo", "--scope", "response"]);
            Assert.Equal(0, response.ExitCode);
            Assert.Contains("ShipCargoResponse", response.Output);
            var all = await RunAsync(["dto-all", "-s", spec]);
            Assert.Equal(1, all.ExitCode);
            Assert.Contains("class Cargo", all.Output);
            Assert.Contains("class ShipCargoResponse", all.Output);
            Assert.Contains("unsupportedSchema", all.Error);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task ListsSampleOperationsAndInspectsAnExactRoute()
    {
        var list = await RunAsync(["list", "-s", Sample]);
        Assert.Equal(0, list.ExitCode);
        Assert.Contains("(27 operations)", list.Output);
        Assert.Contains("DeleteSubscription", list.Output);
        Assert.Contains("GetSubscription", list.Output);
        Assert.Empty(list.Error);

        var inspect = await RunAsync(["inspect", "patch", "/API/SUBSCRIPTIONS/{ID}/PREFERENCES", $"--spec={Sample}"]);
        Assert.Equal(0, inspect.ExitCode);
        Assert.Contains("UpdateSubscriptionPreferences", inspect.Output);
        Assert.Contains("Parameters", inspect.Output);
        Assert.Contains("id (required)", inspect.Output);
        Assert.Contains("Request body (required)", inspect.Output);
        Assert.Contains("application/json (#/components/schemas/UpdateSubscriptionPreferencesRequest)", inspect.Output);
        Assert.Contains("Responses", inspect.Output);
        Assert.Contains("400", inspect.Output);
        Assert.Contains("Authentication", inspect.Output);
        Assert.Empty(inspect.Error);
    }

    [Fact]
    public async Task ValidatesYamlFromAnHttpUrl()
    {
        const string yaml = """
            openapi: 3.1.0
            info: { title: "Remote sample", version: v1 }
            paths: {}
            """;
        using var client = new HttpClient(new StubHandler(request =>
        {
            Assert.Equal("https://example.invalid/api/spec", request.RequestUri!.AbsoluteUri);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(yaml, Encoding.UTF8, "application/yaml")
            };
        }));

        var result = await RunAsync(["validate", "--spec", "https://example.invalid/api/spec"], new OpenApiParser(client));

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Remote sample v1 is valid (0 operations)", result.Output);
        Assert.Empty(result.Error);
    }

    [Fact]
    public async Task ExpandUsesTemplateOptionBeforeTheAbbreviationTemplate()
    {
        var result = await RunAsync([
            "expand", "--spec", Sample, "--api-name", "demo", "api:DEMO:GET:GetAlertSeverities:missing",
            "--template", "csharp-inline"
        ]);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("string[] result", result.Output);
        Assert.Contains("SendAsync", result.Output);
        Assert.DoesNotContain("public static", result.Output);
        Assert.Empty(result.Error);
    }

    [Fact]
    public async Task ExpandWritesAFileWithoutOverwritingAnExistingFile()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, "GetAlertSeverities.cs");
            var args = new[] { "expand", "--spec", Sample, "api:GET:GetAlertSeverities", "-o", path };
            var result = await RunAsync(args);

            Assert.Equal(0, result.ExitCode);
            Assert.Contains($"Wrote {path}", result.Output);
            Assert.Contains("GetAlertSeveritiesAsync(", await File.ReadAllTextAsync(path));
            await File.WriteAllTextAsync(path, "existing code");

            var duplicate = await RunAsync(args);
            Assert.Equal(1, duplicate.ExitCode);
            Assert.Contains("already exists", duplicate.Error);
            Assert.Equal("existing code", await File.ReadAllTextAsync(path));
            Assert.Single(directory.GetFiles());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task ListsAndUsesSelectableTemplates()
    {
        var bundled = await RunAsync(["templates"]);
        Assert.Equal(0, bundled.ExitCode);
        Assert.Equal(["csharp-inline", "csharp-service"], Lines(bundled.Output));
        Assert.Empty(bundled.Error);

        var directory = Directory.CreateTempSubdirectory();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "custom.sbn"), "// {{ model.method_name }}");
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "invalid.name.sbn"), "unused");
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "notes.txt"), "unused");
            var custom = await RunAsync(["templates", "--template-dir", directory.FullName]);

            Assert.Equal(0, custom.ExitCode);
            Assert.Equal(["custom"], Lines(custom.Output));
            var expansion = await RunAsync(["expand", "--spec", Sample, "api:GET:GetAlertSeverities:custom",
                "--template-dir", directory.FullName]);
            Assert.Equal(0, expansion.ExitCode);
            Assert.Equal("// GetAlertSeveritiesAsync\n", expansion.Output);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task SeparatesSpecificationAndGenerationErrorsFromOutput()
    {
        var invalidSpec = await RunAsync(["validate", "--spec", Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".yaml")]);
        Assert.Equal(1, invalidSpec.ExitCode);
        Assert.Empty(invalidSpec.Output);
        Assert.Contains("Could not read the OpenAPI file", invalidSpec.Error);

        var missingTemplate = await RunAsync(["expand", "-s", Sample, "api:GET:GetAlertSeverities:missing"]);
        Assert.Equal(1, missingTemplate.ExitCode);
        Assert.Empty(missingTemplate.Output);
        Assert.Contains("missing.sbn", missingTemplate.Error);

        var partial = await RunAsync(["inspect", "-s", Sample, "GET", "GetAlertSever"]);
        Assert.Equal(1, partial.ExitCode);
        Assert.Empty(partial.Output);
        Assert.Contains("Try GET /api/alerts/severities (GetAlertSeverities)", partial.Error);
    }

    [Theory]
    [InlineData("list", "--bogus", "", "Unknown option")]
    [InlineData("validate", "--spec", "", "requires a value")]
    [InlineData("templates", "--spec", "file.json", "Unknown option")]
    [InlineData("expand", "api:UNKNOWN:List", "--spec=file.json", "HTTP method")]
    [InlineData("inspect", "GET", "--spec=file.json", "begin with 'api:'")]
    [InlineData("list", "--spec=file.json", "-s=other.json", "only be supplied once")]
    [InlineData("unknown", "", "", "Unknown command")]
    public async Task ReportsUsageErrorsBeforeLoadingTheSpecification(
        string command, string first, string second, string message)
    {
        var input = new[] { command, first, second }.Where(value => value.Length > 0).ToArray();
        var result = await RunAsync(input);

        Assert.Equal(2, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.Contains(message, result.Error);
        Assert.Contains("--help", result.Error);
    }

    [Fact]
    public async Task ShowsGlobalAndCommandHelpWithoutLoadingASpec()
    {
        var global = await RunAsync([]);
        Assert.Equal(0, global.ExitCode);
        Assert.Contains("Commands", global.Output);
        Assert.Contains("templates", global.Output);
        Assert.Empty(global.Error);

        var command = await RunAsync(["expand", "--help"]);
        Assert.Equal(0, command.ExitCode);
        Assert.Contains("--template", command.Output);
        Assert.Contains("--output", command.Output);
        Assert.Empty(command.Error);
    }

    [Fact]
    public async Task ReportsCancellation()
    {
        var result = await RunAsync(["validate", "--spec", Sample], cancellationToken: new CancellationToken(canceled: true));
        Assert.Equal(130, result.ExitCode);
        Assert.Contains("canceled", result.Error);
        Assert.Empty(result.Output);
    }

    private static string[] Lines(string value) => value.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);

    private static async Task<(int ExitCode, string Output, string Error)> RunAsync(
        string[] args, IOpenApiParser? parser = null, CancellationToken cancellationToken = default)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exit = await new CliApplication(parser ?? new OpenApiParser(), output, error).RunAsync(args, cancellationToken);
        return (exit, output.ToString(), error.ToString());
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(send(request));
    }
}
