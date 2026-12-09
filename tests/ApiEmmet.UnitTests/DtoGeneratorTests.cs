using System.Text;
using System.Text.Json;
using System.Net;
using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.Generation;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.UnitTests;

public sealed class DtoGeneratorTests
{
    internal const string Document = """
        openapi: 3.1.0
        info: { title: Cargo Catalog, version: '1.0' }
        paths:
          /cargo:
            post:
              operationId: ShipCargo
              requestBody:
                required: true
                content:
                  application/json:
                    schema: { $ref: '#/components/schemas/Cargo' }
              responses:
                '200':
                  description: Cargo receipt
                  content:
                    application/json:
                      schema:
                        type: object
                        required: [received]
                        properties:
                          received: { $ref: '#/components/schemas/Cargo' }
        components:
          schemas:
            Cargo:
              description: "Cargo </summary>\n#error injected https://user:DTO_TEST_MARKER@example.invalid/docs?token=DTO_TEST_MARKER"
              allOf:
                - $ref: '#/components/schemas/CargoBase'
                - type: object
                  required: [phase, nullable-code]
                  properties:
                    phase: { $ref: '#/components/schemas/ShipPhase' }
                    nullable-code: { type: [string, 'null'] }
                    manifest:
                      type: object
                      properties:
                        class: { type: string }
                        getType: { type: integer, format: int64 }
                    addressBook:
                      type: object
                      additionalProperties: { $ref: '#/components/schemas/Partner' }
                    children:
                      type: array
                      items: { $ref: '#/components/schemas/Cargo' }
                    cost: { type: number, format: decimal }
                    ratio: { type: number, format: float }
                    mass: { type: number, format: double }
                    active: { type: boolean }
                    payload: { type: string, format: byte }
                    bookedOn: { type: string, format: date }
                    arrivedAt: { type: string, format: date-time }
                    id: { type: string, format: uuid }
                    trace-id: { type: integer }
                    trace_id: { type: integer }
                    code: { type: integer }
                    Code: { type: integer }
                    risk: { $ref: '#/components/schemas/RiskCode' }
            CargoBase:
              type: object
              required: [kind]
              properties:
                kind: { type: string }
            ShipPhase:
              type: string
              enum: ['ready-now', ready_now, 'in transit']
            RiskCode:
              type: integer
              enum: [-9223372036854775808, 3, 2147483648]
            Partner:
              type: object
              properties:
                cargo: { $ref: '#/components/schemas/Cargo' }
            one-name:
              type: object
              properties: { value: { type: string } }
            one_name:
              type: object
              properties: { value: { type: string } }
            CON:
              type: object
              additionalProperties: false
            class:
              type: object
              additionalProperties: false
            Unsupported:
              oneOf: [{type: string}, {type: integer}]
            Discriminated:
              type: object
              discriminator: { propertyName: kind }
              required: [kind]
              properties: { kind: { type: string } }
            RecursiveArray:
              type: array
              items: { $ref: '#/components/schemas/RecursiveArray' }
        """;

    [Fact]
    public async Task CompilesAndRoundTripsGeneratedModelsWithReferencesAndExactWireValues()
    {
        var document = await ParseAsync();
        var result = await new CSharpDtoGenerator().GenerateSchemaAsync(document, "Cargo",
            new("TestCargo", Suffix: "Dto", Collection: DtoCollection.List, Layout: DtoLayout.MultipleFiles));
        Assert.True(result.Success, string.Join("\n", result.Diagnostics));
        Assert.Equal(5, result.Files.Count);
        var cargo = Assert.Single(result.Files, file => file.FileName == "CargoDto.cs").Code;
        Assert.DoesNotContain("DTO_TEST_MARKER", cargo);
        Assert.DoesNotContain("\n#error", cargo);
        Assert.Contains("&lt;/summary&gt;", cargo);
        Assert.Contains("required string? NullableCode", cargo);
        Assert.Contains("required string Kind", cargo);
        Assert.Contains("List<CargoDto>?", cargo);
        Assert.Contains("Dictionary<string, PartnerDto>?", cargo);
        Assert.Contains("DateOnly? BookedOn", cargo);
        Assert.Contains("DateTimeOffset? ArrivedAt", cargo);
        Assert.Contains("Guid? Id", cargo);
        Assert.Contains("byte[]? Payload", cargo);
        Assert.Contains("double? Mass", cargo);
        Assert.Contains("decimal? Cost", cargo);
        Assert.Contains("float? Ratio", cargo);
        Assert.Contains("bool? Active", cargo);
        Assert.Contains("int? TraceId_2", cargo);
        using var compiled = CSharpCodeGeneratorTests.CompileDocuments(result.Files.Select(file => file.Code));
        var type = compiled.Assembly.GetType("TestCargo.CargoDto", true)!;
        const string input = """
            {"kind":"shipping","phase":"ready_now","nullable-code":null,"risk":2147483648,
             "trace-id":1,"trace_id":2,"payload":"AQI=","children":[],"other":"preserved",
             "addressBook":{"pilot":{"cargo":{"kind":"nested","phase":"ready-now","nullable-code":null}}}}
            """;
        var instance = JsonSerializer.Deserialize(input, type);
        using var roundTrip = JsonDocument.Parse(JsonSerializer.Serialize(instance, type));
        var root = roundTrip.RootElement;
        Assert.Equal("ready_now", root.GetProperty("phase").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("nullable-code").ValueKind);
        Assert.Equal(2147483648L, root.GetProperty("risk").GetInt64());
        Assert.Equal("AQI=", root.GetProperty("payload").GetString());
        Assert.Equal("preserved", root.GetProperty("other").GetString());
        Assert.Equal(1, root.GetProperty("trace-id").GetInt32());
        Assert.Equal(2, root.GetProperty("trace_id").GetInt32());
        Assert.False(root.TryGetProperty("active", out _));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize("""{"kind":"shipping","phase":"ready_now"}""", type));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize(input.Replace("ready_now", "READY_NOW"), type));
    }

    [Fact]
    public async Task GeneratesConsistentModelNamesAndSupportsPartialAllOutput()
    {
        var document = await ParseAsync();
        var generator = new CSharpDtoGenerator();
        var options = new DtoOptions(Naming: DtoNaming.Preserve, XmlDocumentation: false, Layout: DtoLayout.MultipleFiles);
        var first = await generator.GenerateAllAsync(document, options);
        var second = await generator.GenerateAllAsync(document with
        {
            Schemas = document.Schemas.Reverse().ToDictionary()
        }, options);
        Assert.Equal(first.Files, second.Files);
        Assert.Equal(first.Diagnostics, second.Diagnostics);
        Assert.Equal(3, first.Diagnostics.Count);
        Assert.All(first.Files, file => Assert.Matches(@"^[A-Za-z_][A-Za-z0-9_]+\.cs$", file.FileName));
        Assert.Equal(first.Files.Count, first.Files.Select(file => file.FileName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Contains(first.Files, file => file.FileName == "ModelCON.cs");
        Assert.Contains(first.Files, file => file.FileName == "Modelclass.cs");
        Assert.Contains(first.Files, file => file.FileName.StartsWith("ShipCargoResponse_", StringComparison.Ordinal));
        Assert.Single(first.Files, file => file.FileName == "Cargo.cs");
        Assert.DoesNotContain(first.Files, file => file.Code.Contains("///", StringComparison.Ordinal));
        using var compiled = CSharpCodeGeneratorTests.CompileDocuments(first.Files.Select(file => file.Code));
        Assert.False(first.Success);
        Assert.All(first.Diagnostics, item => Assert.Equal("unsupportedSchema", item.Code));
    }

    [Fact]
    public async Task GeneratesCombinedServiceAndSupportsEndpointScopes()
    {
        var document = await ParseAsync();
        var match = new EndpointMatch(new("cargo", document), Assert.Single(document.Operations));
        var generator = new CSharpDtoGenerator();
        var request = await generator.GenerateEndpointAsync(match, DtoEndpointScope.Request);
        var response = await generator.GenerateEndpointAsync(match, DtoEndpointScope.Response);
        Assert.True(request.Success);
        Assert.True(response.Success);
        Assert.DoesNotContain("ShipCargoResponse", Assert.Single(request.Files).Code);
        Assert.Contains("ShipCargoResponse", Assert.Single(response.Files).Code);
        var result = await generator.GenerateMethodAsync(match);
        Assert.True(result.Success, string.Join("\n", result.Diagnostics));
        var code = Assert.Single(result.Files).Code;
        Assert.Contains("Cargo body", code);
        Assert.Contains("ShipCargoResponse", code);
        Assert.Contains("ShipCargoAsync", code);
        using var compiled = CSharpCodeGeneratorTests.CompileDocuments([code]);
        var method = compiled.Assembly.GetType("ApiEmmet.Generated.ApiClient")!.GetMethod("ShipCargoAsync")!;
        var cargo = compiled.Assembly.GetType("ApiEmmet.Generated.Cargo", true)!;
        const string payload = """{"kind":"cargo","phase":"in transit","nullable-code":null,"code":1,"Code":2}""";
        using var client = new HttpClient(new CargoHandler(payload)) { BaseAddress = new("https://example.invalid/") };
        var responseTask = (Task)method.Invoke(null, [client, JsonSerializer.Deserialize(payload, cargo), CancellationToken.None])!;
        await responseTask;
        var received = responseTask.GetType().GetProperty("Result")!.GetValue(responseTask);
        using var roundTrip = JsonDocument.Parse(JsonSerializer.Serialize(received));
        Assert.Equal(1, roundTrip.RootElement.GetProperty("received").GetProperty("code").GetInt32());
        Assert.Equal(2, roundTrip.RootElement.GetProperty("received").GetProperty("Code").GetInt32());
        Assert.Empty((await generator.GenerateMethodAsync(match, template: "csharp-inline")).Files);
    }

    [Theory]
    [InlineData("archive.yaml", "listFolderRoots")]
    [InlineData("ledger.yaml", "list_ledger_reports")]
    [InlineData("imaging.yaml", "getTileHealth")]
    [InlineData("policy.json", "FETCH.CombinedPolicy")]
    [InlineData("courier.json", "stage-dispatch")]
    public async Task GeneratesFromIndependentOpenApiAndSwaggerFixtures(string file, string operationId)
    {
        var parsed = await new OpenApiParser().ParseFileAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures",
            "Compatibility", file));
        Assert.True(parsed.Success);
        var document = parsed.Specification!;
        var operation = Assert.Single(document.Operations, operation => operation.OperationId == operationId);
        var result = await new CSharpDtoGenerator().GenerateMethodAsync(new(new("external", document), operation));
        Assert.True(result.Success, string.Join("\n", result.Diagnostics));
        Assert.All(result.Files, file => Assert.DoesNotContain("SYNTHETIC_", file.Code));
        using var compiled = CSharpCodeGeneratorTests.CompileDocuments(result.Files.Select(file => file.Code));
    }

    [Fact]
    public async Task AppliesReferenceNullabilityNarrowingAndReportsOtherSiblingConstraints()
    {
        var document = await ParseAsync("""
            openapi: 3.1.0
            info: { title: Nullable Catalog, version: '1' }
            paths: {}
            components:
              schemas:
                NullableCode: { type: [string, 'null'] }
                Group:
                  type: object
                  required: [original, narrowed]
                  properties:
                    original: { $ref: '#/components/schemas/NullableCode' }
                    narrowed: { $ref: '#/components/schemas/NullableCode', type: string }
                UnsupportedGroup:
                  type: object
                  properties:
                    code: { $ref: '#/components/schemas/NullableCode', minLength: 2 }
            """);
        var generator = new CSharpDtoGenerator();
        var result = await generator.GenerateSchemaAsync(document, "Group");
        Assert.True(result.Success, string.Join("\n", result.Diagnostics));
        var code = Assert.Single(result.Files).Code;
        Assert.Contains("required string? Original", code);
        Assert.Contains("required string Narrowed", code);
        using var compiled = CSharpCodeGeneratorTests.CompileDocuments([code]);
        var unsupported = await generator.GenerateSchemaAsync(document, "UnsupportedGroup");
        Assert.Empty(unsupported.Files);
        Assert.Contains("minLength", Assert.Single(unsupported.Diagnostics).Message);
    }

    [Fact]
    public async Task DistinguishesRequirednessAndOpenApi30Nullability()
    {
        var document = await ParseAsync("""
            openapi: 3.0.3
            info: { title: Prior Version, version: '1' }
            paths: {}
            components:
              schemas:
                Cargo30:
                  type: object
                  required: [nullableRequired, requiredInt]
                  properties:
                    nullableRequired: { type: string, nullable: true }
                    requiredInt: { type: integer }
                    optionalInt: { type: integer }
            """);
        var output = await new CSharpDtoGenerator().GenerateSchemaAsync(document, "Cargo30");
        var code = Assert.Single(output.Files).Code;
        Assert.Contains("required string? NullableRequired", code);
        Assert.Contains("required int RequiredInt", code);
        Assert.Contains("public int? OptionalInt", code);
        using var compiled = CSharpCodeGeneratorTests.CompileDocuments([code]);
    }

    [Fact]
    public async Task RejectsUnsafeOptionsAndUnknownSchemasAndHonorsCancellation()
    {
        var document = await ParseAsync();
        var generator = new CSharpDtoGenerator();
        Assert.Equal("schemaNotFound", Assert.Single((await generator.GenerateSchemaAsync(document, "../../missing")).Diagnostics).Code);
        Assert.Equal("invalidOptions", Assert.Single((await generator.GenerateSchemaAsync(document, "Cargo", new("A; evil"))).Diagnostics).Code);
        Assert.Equal("invalidOptions", Assert.Single((await generator.GenerateSchemaAsync(document, "Cargo", new(Suffix: "../"))).Diagnostics).Code);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            generator.GenerateAllAsync(document, cancellationToken: new(true)));
    }

    [Fact]
    public void DtoAbbreviationsDoNotReinterpretExistingMethodOrTemplateFields()
    {
        Assert.False(DtoAbbreviation.TryParseSchema("api:GET:dto:template", out _, out _));
        Assert.True(DtoAbbreviation.TryParseSchema("api:GET:dto:A%3AB:model", out var alias, out var name));
        Assert.Equal("GET", alias);
        Assert.Equal("A:B", name);
        Assert.Equal("api:cargo:POST:ShipCargo:with-dtos",
            DtoAbbreviation.MethodOnly("api:cargo:POST:ShipCargo:with-dtos", out var combined));
        Assert.False(combined);
        Assert.Equal("api:cargo:POST:ShipCargo:csharp-service",
            DtoAbbreviation.MethodOnly("api:cargo:POST:ShipCargo:csharp-service:with-dtos", out combined));
        Assert.True(combined);
    }

    private static async Task<OpenApiSpecification> ParseAsync(string source = Document)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(source));
        var result = await new OpenApiParser().ParseAsync(stream);
        Assert.True(result.Success, string.Join("\n", result.Diagnostics));
        return result.Specification!;
    }

    private sealed class CargoHandler(string payload) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            Assert.Equal(1, body.RootElement.GetProperty("code").GetInt32());
            Assert.Equal(2, body.RootElement.GetProperty("Code").GetInt32());
            return new(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"received\":" + payload + "}", Encoding.UTF8, "application/json")
            };
        }
    }
}
