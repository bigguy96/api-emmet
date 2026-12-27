using System.Text;
using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.Generation;
using ApiEmmet.Core.OpenApi;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ApiEmmet.UnitTests;

public sealed class ProfileTests
{
    [Theory]
    [InlineData("courier.json")]
    [InlineData("archive.yaml")]
    [InlineData("ledger.yaml")]
    [InlineData("imaging.yaml")]
    [InlineData("policy.json")]
    public async Task CompilesIndependentLegacyContracts(string file)
    {
        var spec = (await new OpenApiParser().ParseFileAsync(Path.Combine(AppContext.BaseDirectory,
            "Fixtures", "Compatibility", file))).Specification!;
        var accepted = new List<ApiOperation>();
        foreach (var operation in spec.Operations)
        {
            if (operation.OperationId is "list_folder_chains" or "pick-policy" or "pick_policy")
            {
                var result = await new CSharpDtoGenerator().GenerateMethodAsync(
                    new(new("api", spec), operation), new(Selection: new(GenerationProfiles.Legacy)));
                Assert.False(result.Success);
                Assert.NotEmpty(result.Diagnostics);
            }
            else accepted.Add(operation);
        }
        await VerifyLegacyAsync(spec with { Operations = accepted });
    }

    [Fact]
    public async Task IsolatesParallelRendersAndReloadsWithoutLeakingState()
    {
        var api = await CargoAsync();
        var endpoint = new EndpointMatch(new("api", api), api.Operations.Single());
        var generator = new CSharpCodeGenerator();
        var tasks = Enumerable.Range(0, 16).Select(i => generator.GenerateAsync(endpoint, options:
            new() { Selection = new(i % 2 == 0 ? GenerationProfiles.Legacy : GenerationProfiles.Modern) }));
        var results = await Task.WhenAll(tasks);
        Assert.All(results, result => Assert.True(result.Success));
        Assert.Equal(2, results.Select(result => result.Code).Distinct().Count());
        Assert.Empty((await TemplatePacks.ReloadAsync()).Diagnostics);
        Assert.Equal(results[1].Code, (await generator.GenerateAsync(endpoint)).Code);
    }

    [Fact]
    public async Task RejectsUnsafeExpressionsAndBoundsWorkEvenWithoutOutput()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var api = await CargoAsync();
            var endpoint = new EndpointMatch(new("api", api), api.Operations.Single());
            var generator = new CSharpCodeGenerator(directory.FullName);
            var file = Path.Combine(directory.FullName, "test.sbn");
            foreach (var expression in new[] { "model.get_type", "model.method_name.get_type", "environment",
                "process.start", "file.read_all_text", "http.get", "credentials", "import model", "include '/outside.sbn'" })
            {
                await File.WriteAllTextAsync(file, "{{ " + expression + " }}");
                var result = await generator.GenerateAsync(endpoint, "test");
                Assert.False(result.Success, expression);
                Assert.Null(result.Code);
            }
            var loops = string.Concat(Enumerable.Range(0, 20).Select(i => $"{{{{ for arg{i} in model.method_arguments }}}}"));
            await File.WriteAllTextAsync(file, loops + "{{ x = model.http_method }}" +
                string.Concat(Enumerable.Repeat("{{ end }}", 20)) + "complete");
            // The renderer can hit its own work limit before a 40 ms timer fires.
            // Cancel an outstanding generation explicitly and test the independent limit below.
            using var cancel = new CancellationTokenSource();
            var pending = generator.GenerateAsync(endpoint, "test", cancellationToken: cancel.Token);
            Assert.False(pending.IsCompleted);
            cancel.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending.WaitAsync(TimeSpan.FromSeconds(6)));
            var bounded = await generator.GenerateAsync(endpoint, "test").WaitAsync(TimeSpan.FromSeconds(7));
            Assert.False(bounded.Success);
            Assert.Equal(CodeGenerationErrorCode.TemplateRender, Assert.Single(bounded.Diagnostics).Code);
        }
        finally { directory.Delete(true); }
    }

    [Fact]
    public async Task CompilesOrdinaryParameterNamesInLegacyHelpers()
    {
        const string yaml = """
            openapi: 3.0.3
            info: { title: Query, version: '1' }
            paths:
              /lookup:
                get:
                  operationId: lookup
                  parameters:
                    - { in: query, name: value, schema: { type: string } }
                    - { in: query, name: error, schema: { type: string } }
                    - { in: query, name: text, schema: { type: string } }
                    - { in: query, name: date, schema: { type: string, format: date } }
                  responses:
                    '200':
                      description: Reply
                      content:
                        application/json:
                          schema: { type: string }
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(yaml));
        var api = (await new OpenApiParser().ParseAsync(stream)).Specification!;
        await VerifyLegacyAsync(api);
    }

    [Fact]
    public async Task PreservesLegacyRequirednessAndValueTypes()
    {
        var api = await CargoAsync();
        var result = await new CSharpDtoGenerator().GenerateSchemaAsync(api, "Cargo",
            new(Selection: new(GenerationProfiles.Legacy)));
        var code = Assert.Single(result.Files).Code;
        Assert.Contains("Required.AllowNull", code);
        Assert.Contains("Required.Always", code);
        Assert.Contains("Required.DisallowNull", code);
        Assert.Contains("string BookedOn", code);
        Assert.Contains("decimal? Cost", code);
        Assert.Contains("RiskCode? Risk", code);
        Assert.Contains("Cargo[] Children", code);
        Assert.DoesNotContain("string?", code);
        Assert.Throws<ArgumentException>(() => GenerationProfiles.Resolve(new(GenerationProfiles.Legacy, Serializer: "System.Text.Json")));
    }

    [Theory]
    [InlineData("TargetFramework", "net10.0-windows", GenerationProfiles.Modern)]
    [InlineData("TargetFrameworkVersion", "v4.7.2", GenerationProfiles.Legacy)]
    [InlineData("TargetFrameworks", "net10.0;net472", null)]
    [InlineData("TargetFramework", "$(Custom)", null)]
    public void DetectsLiteralProjects(string property, string value, string? expected)
    {
        var result = GenerationProfiles.Detect([$"<Project xmlns='urn:test'><PropertyGroup><{property}>{value}</{property}></PropertyGroup></Project>"]);
        Assert.Equal(expected, result.Suggested);
        Assert.Null(GenerationProfiles.Detect(["<Project><PropertyGroup><TargetFramework>net472</TargetFramework><LangVersion>7.0</LangVersion></PropertyGroup></Project>"]).Suggested);
    }

    private static async Task<OpenApiSpecification> CargoAsync()
    {
        using var source = new MemoryStream(Encoding.UTF8.GetBytes(DtoGeneratorTests.Document));
        return (await new OpenApiParser().ParseAsync(source)).Specification!;
    }

    [Fact]
    public async Task CompilesLegacyProjects()
    {
        await VerifyLegacyAsync(await CargoAsync());
        var auth = (await new OpenApiParser().ParseFileAsync(AuthenticationGenerationTests.Fixture)).Specification!;
        await VerifyLegacyAsync(auth with { Operations = auth.Operations.Where(o => o.OperationId == "Publish").ToArray() });
        var sample = (await new OpenApiParser().ParseFileAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "SampleApi.openapi.json"))).Specification!;
        await VerifyLegacyAsync(sample);
    }

    internal static async Task VerifyLegacyAsync(OpenApiSpecification specification)
    {
        var documents = new List<SyntaxTree>();
        foreach (var operation in specification.Operations)
        {
            var endpoint = new EndpointMatch(new("api", specification), operation);
            var options = new CSharpGenerationOptions(CSharpAuthenticationMode.CredentialProvider)
            {
                AuthenticationAlternative = operation.OperationId == "Publish" ? 0 : null,
                Selection = new(GenerationProfiles.Legacy),
                ResponseMediaType = operation.OperationId == "DownloadAlternative" ? "text/plain" : null,
                DownloadStrategy = operation.OperationId == "DownloadSecure" ? DownloadStrategy.Owned : DownloadStrategy.Destination,
                IncludeDownloadMetadata = operation.OperationId == "DownloadPdf"
            };
            var result = await new CSharpDtoGenerator().GenerateMethodAsync(endpoint, new($"Test.Case{documents.Count}"),
                methodOptions: options);
            Assert.True(result.Success, string.Join("\n", result.Diagnostics));
            var code = Assert.Single(result.Files).Code;
            Assert.DoesNotContain("System.Text.Json", code);
            if (operation.OperationId == "lookup") Assert.Contains("\"value\" + \"=\"", code);
            if (operation.OperationId == "upload-scan") Assert.Contains("\"file\"", code);
            Add(code);
            if (operation.Path.StartsWith("/transfers/", StringComparison.Ordinal))
            {
                var generator = new CSharpCodeGenerator();
                var method = await generator.GenerateAsync(endpoint, options: options);
                var inline = await generator.GenerateAsync(endpoint, "csharp-inline", options);
                Assert.True(method.Success && inline.Success);
                Add($"class Inline{documents.Count} {{ {FileTransferTests.InlineVersion(method.Code!, inline.Code!)} }}");
                if (method.SupportFile != null && !documents.Any(t => t.ToString().StartsWith("namespace ApiEmmet.Transfer")))
                    Add(method.SupportFile.Code);
            }
            void Add(string text) => documents.Add(CSharpSyntaxTree.ParseText(text, new(LanguageVersion.CSharp7_3),
                operation.OperationId ?? operation.Path));
        }

        string[] references = ["mscorlib", "System", "System.Core", "System.Net.Http", "System.Xml", "Newtonsoft.Json"];
        var compilation = CSharpCompilation.Create("Legacy", documents,
            references.Select(name => MetadataReference.CreateFromFile(Path.Combine(AppContext.BaseDirectory, "LegacyRefs", name + ".dll"))),
            new(OutputKind.DynamicallyLinkedLibrary));
        var emitted = compilation.Emit(Stream.Null);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
    }

    [Fact]
    public async Task ValidatesAndReloadsCustomPacks()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var files = await TemplatePacks.ScaffoldAsync("team");
            foreach (var (name, source) in files)
            {
                var path = Path.Combine(root.FullName, name);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                await File.WriteAllTextAsync(path, source);
            }
            var api = await CargoAsync();
            var endpoint = new EndpointMatch(new("api", api), api.Operations.Single());
            var options = new CSharpGenerationOptions { Selection = new(Pack: "team", Directories: [root.FullName]) };
            var generator = new CSharpCodeGenerator();
            var entry = Path.Combine(root.FullName, "csharp-service.sbn");
            await File.WriteAllTextAsync(entry, "{{ include 'prefix.sbn' }}");
            await File.WriteAllTextAsync(Path.Combine(root.FullName, "prefix.sbn"), "// {{ profile.id }} {{ endpoint.path }}");
            Assert.Equal("// csharp-net10 /cargo\n", (await generator.GenerateAsync(endpoint, options: options)).Code);
            Assert.NotEmpty((await TemplatePacks.DiscoverAsync([root.FullName, root.FullName])).Diagnostics);
            foreach (var bad in new[] { "{{ include '../other.sbn' }}", "{{ include '/outside.sbn' }}",
                "{{ include 'C:/outside.sbn' }}", "{{ include 'https://example.invalid/part.sbn' }}", "{{ include 'missing.sbn' }}",
                "{{ include 'csharp-service.sbn' }}", "{{ if }}", "{{ model.get_type }}", "{{ env.HOME }}",
                "{{ while true }}x{{ end }}", "{{ for i in 1..999999 }}x{{ end }}", new string('x', 66000) })
            {
                await File.WriteAllTextAsync(entry, bad);
                Assert.False((await generator.GenerateAsync(endpoint, options: options)).Success, bad[..Math.Min(bad.Length, 40)]);
            }
            // Valid data-only loops can still amplify output. Require an error instead of truncated source.
            var nested = string.Concat(Enumerable.Range(0, 6).Select(i => $"{{{{ for arg{i} in model.method_arguments }}}}"));
            await File.WriteAllTextAsync(entry, nested + new string('x', 4096) + string.Concat(Enumerable.Repeat("{{ end }}", 6)));
            var excessive = await generator.GenerateAsync(endpoint, options: options);
            Assert.False(excessive.Success);
            Assert.Equal(CodeGenerationErrorCode.TemplateRender, Assert.Single(excessive.Diagnostics).Code);
            await File.WriteAllTextAsync(entry, files["csharp-service.sbn"]);
            foreach (var invalid in new[] { "{}", files["manifest.json"].Replace("team", "csharp-net10"),
                files["manifest.json"].Replace("\"contextVersion\": 1", "\"contextVersion\": 9"),
                files["manifest.json"].Replace("multipart", "arbitrary") })
            {
                await File.WriteAllTextAsync(Path.Combine(root.FullName, "manifest.json"), invalid);
                Assert.NotEmpty((await TemplatePacks.DiscoverAsync([root.FullName])).Diagnostics);
            }
            await Assert.ThrowsAsync<OperationCanceledException>(() => TemplatePacks.DiscoverAsync([], new(true)));
        }
        finally { root.Delete(true); }
    }
}
