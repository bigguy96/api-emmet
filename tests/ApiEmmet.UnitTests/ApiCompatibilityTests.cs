
using System.Text.Json;
using System.Text.RegularExpressions;
using ApiEmmet.Cli;
using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.Generation;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.UnitTests;

public sealed partial class ApiCompatibilityTests
{
    private static readonly string Fixtures = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Compatibility");
    private static readonly OpenApiParser Parser = new();
    private const string Dtos = """
        public sealed record CargoAddress(string PostalCode);
        public sealed record DispatchRecord(CargoAddress Destination);
        public sealed record FolderMetadata(string? DisplayLabel);
        public sealed record FolderNode(Guid Id, FolderNode[] Children, FolderMetadata? Metadata);
        public sealed record LedgerEntry(long ReportNo);
        public sealed record CompositePolicy(string? Label, int? Priority);
        """;

    public static IEnumerable<object[]> Aliases() => ReadFixtures().Select(spec => new object[] { spec.Alias });

    [Theory]
    [MemberData(nameof(Aliases))]
    public async Task DiscoversAndCompilesBothTemplatesWithIndependentDtos(string alias)
    {
        var fixture = ReadFixtures().Single(spec => spec.Alias == alias);
        var path = Path.Combine(Fixtures, fixture.File);
        var parsed = await Parser.ParseFileAsync(path);
        Assert.True(parsed.Success, string.Join("\n", parsed.Diagnostics));
        var spec = Assert.IsType<OpenApiSpecification>(parsed.Specification);
        Assert.Equal(fixture.Operations.Length, spec.Operations.Count);

        var resolver = new EndpointResolver([new(alias, spec)]);
        var generator = new CSharpCodeGenerator();
        var cliList = await RunCliAsync("list", "--spec", path);
        Assert.Equal(0, cliList.Exit);
        Assert.Contains($"({fixture.Operations.Length} operations)", cliList.Output);
        List<string> generated = [];
        var support = new HashSet<string>(StringComparer.Ordinal);
        foreach (var expected in fixture.Operations)
        {
            var operation = Assert.Single(spec.Operations, op => op.Method.Method == expected.Method && op.Path == expected.Path);
            Assert.Equal(expected.Id, operation.OperationId);
            Assert.Contains(expected.Id ?? "(no operation ID)", cliList.Output);
            var selector = expected.Id ?? expected.Path;
            var parsedAbbreviation = new AbbreviationParser().Parse($"api:{alias}:{expected.Method}:{selector}:csharp-service");
            var match = Assert.IsType<EndpointMatch>(resolver.Resolve(Assert.IsType<GenerationRequest>(parsedAbbreviation.Request)).Match);
            Assert.Same(operation, match.Operation);

            var cliInspect = await RunCliAsync("inspect", "--spec", path, expected.Method, selector);
            Assert.Equal(0, cliInspect.Exit);
            Assert.Contains(expected.Path, cliInspect.Output);
            var service = await generator.GenerateAsync(match, "csharp-service");
            var inline = await generator.GenerateAsync(match, "csharp-inline");
            Assert.Equal(expected.Supported, service.Success);
            Assert.Equal(expected.Supported, inline.Success);
            Assert.Equal(expected.Supported, generator.CheckSupport(match) is null);
            var serviceCli = await RunCliAsync("expand", "--spec", path, "--api-name", alias,
                $"api:{alias}:{expected.Method}:{selector}:csharp-service");
            var inlineCli = await RunCliAsync("expand", "--spec", path, "--api-name", alias,
                $"api:{alias}:{expected.Method}:{selector}:csharp-inline");
            if (!expected.Supported)
            {
                Assert.All(new[] { service, inline }, result =>
                {
                    var diagnostic = Assert.Single(result.Diagnostics);
                    Assert.Equal(CodeGenerationErrorCode.UnsupportedOperation, diagnostic.Code);
                    Assert.Contains(expected.Diagnostic!, diagnostic.Message, StringComparison.OrdinalIgnoreCase);
                });
                Assert.All(new[] { serviceCli, inlineCli }, result =>
                {
                    Assert.Equal(1, result.Exit);
                    Assert.Empty(result.Output);
                    Assert.Contains(expected.Diagnostic!, result.Error, StringComparison.OrdinalIgnoreCase);
                });
                continue;
            }

            var method = Assert.IsType<string>(service.Code);
            var snippet = Assert.IsType<string>(inline.Code);
            Assert.Equal(0, serviceCli.Exit);
            Assert.Equal(0, inlineCli.Exit);
            Assert.Equal(method.Trim(), serviceCli.Output.Trim());
            Assert.Equal(snippet.Trim(), inlineCli.Output.Trim());
            Assert.DoesNotContain("SYNTHETIC_", method);
            Assert.DoesNotContain("SYNTHETIC_", snippet);
            if (operation.Security.SelectMany(alternative => alternative.Requirements).Any())
            {
                Assert.Contains("await authenticate(request, cancellationToken)", method);
                Assert.Contains("await authenticate(request, cancellationToken)", snippet);
            }
            if (expected.Id is "pick-policy" or "pick_policy")
            {
                Assert.Contains("System.Text.Json.JsonElement", method);
            }
            generated.Add(method);
            generated.Add(WrapInline(method, snippet));
            if (service.SupportFile is { } file)
            {
                support.Add(file.Code);
            }
        }

        using var compiled = CSharpCodeGeneratorTests.Compile(string.Join("\n", generated), Dtos, support.ToArray());
    }

    [Fact]
    public async Task PreservesNestedRecursiveSchemaAndThreeAuthenticationSchemes()
    {
        var archive = (await Parser.ParseFileAsync(Path.Combine(Fixtures, "archive.yaml"))).Specification!;
        var node = archive.Schemas["#/components/schemas/FolderNode"];
        Assert.Equal("#/components/schemas/FolderNode", node.Properties["children"].Items!.Reference);
        Assert.Equal("#/components/schemas/FolderMetadata", node.Properties["metadata"].Reference);
        Assert.Contains(ApiSchemaType.Null, archive.Schemas["#/components/schemas/FolderMetadata"].Types);
        Assert.Equal("bearer", archive.SecuritySchemes["treeBearer"].Scheme);

        var courier = (await Parser.ParseFileAsync(Path.Combine(Fixtures, "courier.json"))).Specification!;
        Assert.Equal("#/components/schemas/CargoAddress", courier.Schemas["#/components/schemas/DispatchRecord"]
            .Properties["destination"].Reference);
        Assert.Equal("X-Dispatch-Key", courier.SecuritySchemes["dispatchKey"].Name);
        Assert.Equal(ApiParameterLocation.Header, courier.SecuritySchemes["dispatchKey"].Location);

        var ledger = (await Parser.ParseFileAsync(Path.Combine(Fixtures, "ledger.yaml"))).Specification!;
        var oauth = ledger.Operations.Single(op => op.OperationId == "read.ledger-entry").Security.Single().Requirements.Single();
        Assert.Equal("oauth2", ledger.SecuritySchemes[oauth.SchemeId].Type, ignoreCase: true);
        Assert.Equal("reports.read", Assert.Single(oauth.Scopes));
    }

    [Fact]
    public async Task CapabilityChecksDoNotWalkUnrelatedOperationsToAssignMethodNames()
    {
        var specification = (await Parser.ParseFileAsync(Path.Combine(Fixtures, "imaging.yaml"))).Specification!;
        var health = specification.Operations.Single(operation => operation.OperationId == "getTileHealth");
        var alias = new NamedApiSpecification("imaging", specification with { Operations = new PointLookupOnly(health) });

        Assert.Null(new CSharpCodeGenerator().CheckSupport(new(alias, health)));
    }

    [Fact]
    public async Task RejectsInvalidSpecificationWithoutPrintingEmbeddedUriCredentials()
    {
        const string marker = "SYNTHETIC_COMPATIBILITY_SECRET";
        using var file = new TemporarySpec($$"""
            openapi: 3.1.0
            info: { title: Invalid External Schema, version: '1' }
            paths:
              /catalog:
                get:
                  responses:
                    '200':
                      description: OK
                      content:
                        application/json:
                          schema: { $ref: 'https://example.invalid/schema?access_token={{marker}}#/Item' }
            """);
        var parsed = await Parser.ParseFileAsync(file.Path);
        Assert.False(parsed.Success);
        Assert.DoesNotContain(marker, string.Join("\n", parsed.Diagnostics));
        var cli = await RunCliAsync("validate", "--spec", file.Path);
        Assert.Equal(1, cli.Exit);
        Assert.Empty(cli.Output);
        Assert.Contains("reference", cli.Error, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(marker, cli.Error);
    }

    private static string WrapInline(string service, string inline)
    {
        var match = MethodName().Match(service);
        Assert.True(match.Success, service);
        var name = match.Groups[1];
        var brace = service.IndexOf("\n{", StringComparison.Ordinal);
        Assert.True(brace > name.Index);
        var declaration = service[..name.Index] + "Inline" + service[name.Index..brace];
        var returnValue = service.Contains("return result;", StringComparison.Ordinal) ? "\nreturn result;" : "";
        return declaration + "\n{\n" + inline + returnValue + "\n}";
    }

    [GeneratedRegex(@"^public static async [^\r\n]+ ([^\s(]+)\(", RegexOptions.CultureInvariant)]
    private static partial Regex MethodName();

    private static async Task<(int Exit, string Output, string Error)> RunCliAsync(params string[] args)
    {
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        var exit = await new CliApplication(Parser, stdout, stderr).RunAsync(args);
        return (exit, stdout.ToString(), stderr.ToString());
    }

    private static Fixture[] ReadFixtures() =>
        JsonSerializer.Deserialize<Fixture[]>(File.ReadAllText(Path.Combine(Fixtures, "manifest.json")),
            JsonSerializerOptions.Web)!;

    private sealed record Fixture(string Alias, string File, ExpectedOperation[] Operations);
    private sealed record ExpectedOperation(string Method, string Path, string? Id, bool Supported, string? Diagnostic);

    private sealed class PointLookupOnly(ApiOperation operation) : IReadOnlyList<ApiOperation>
    {
        public int Count => 1;
        public ApiOperation this[int index] => index == 0 ? operation : throw new ArgumentOutOfRangeException(nameof(index));
        public IEnumerator<ApiOperation> GetEnumerator() =>
            throw new InvalidOperationException("Capability checks should use only the requested operation.");
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class TemporarySpec : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid() + ".yaml");
        public TemporarySpec(string text) => File.WriteAllText(Path, text);
        public void Dispose() => File.Delete(Path);
    }
}
