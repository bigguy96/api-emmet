using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.OpenApi;

internal static class TransferExamples
{
    public const string SampleToken = "synthetic-transfer-token";
    public const string SampleKey = "synthetic-transfer-key";
    private const int BlockSize = 16 * 1024;
    private const int LargeBytes = 32 * 1024 * 1024;
    private static readonly byte[] Pdf = "%PDF-1.7\nSynthetic sample document\n%%EOF\n"u8.ToArray();
    private static readonly byte[] Block = Enumerable.Range(0, BlockSize).Select(value => (byte)(value % 251)).ToArray();
    private static readonly byte[] Zip = CreateZip();

    public static void Map(WebApplication app)
    {
        var routes = app.MapGroup("/transfers").WithGroupName("transfers");
        routes.MapPost("/document", (HttpRequest request, CancellationToken token) => ReadFiles(request, ["document"], "document", token))
            .WithName("UploadDocument");
        routes.MapPost("/attachments", (HttpRequest request, CancellationToken token) => ReadFiles(request, ["attachments", "cover"], "attachments", token))
            .WithName("UploadAttachments");
        routes.MapPost("/metadata", (HttpRequest request, CancellationToken token) => ReadFiles(request, ["document"], null, token))
            .WithName("UploadMetadata");
        routes.MapPost("/raw", async (HttpRequest request, CancellationToken token) =>
            Results.Ok(await HashAsync([request.Body], token))).WithName("UploadRaw");
        routes.MapPost("/form", async (HttpRequest request, CancellationToken token) =>
        {
            var form = await request.ReadFormAsync(token);
            return Results.Text(string.Join("|", form["message"].Concat(form["tag"])));
        }).WithName("SubmitTransferForm");
        routes.MapGet("/pdf", (bool? missing) => missing == true
            ? Results.Problem("The synthetic document does not exist.", statusCode: 404)
            : Results.File(Pdf, "application/pdf", "sample.pdf")).WithName("DownloadPdf");
        routes.MapGet("/zip", () => Results.File(Zip, "application/zip", "sample.zip")).WithName("DownloadZip");
        routes.MapGet("/large", async (HttpResponse response, CancellationToken token) =>
        {
            response.ContentType = "application/octet-stream";
            response.ContentLength = LargeBytes;
            for (var offset = 0; offset < LargeBytes; offset += Block.Length)
            {
                await response.Body.WriteAsync(Block, token);
            }
        }).WithName("DownloadLargeTransfer");
        routes.MapPost("/secure", async (HttpRequest request, CancellationToken token) =>
            IsAuthorized(request) ? Results.Ok(await HashAsync([request.Body], token)) : Results.Unauthorized())
            .WithName("UploadSecure");
        routes.MapGet("/secure", (HttpRequest request) => IsAuthorized(request)
            ? Results.File(Pdf, "application/pdf", "sample.pdf") : Results.Unauthorized()).WithName("DownloadSecure");
        routes.MapGet("/media", (HttpRequest request) => request.Headers.Accept.ToString().Contains("text/plain", StringComparison.OrdinalIgnoreCase)
            ? Results.Text("Synthetic status") : Results.File(Pdf, "application/pdf", "sample.pdf")).WithName("DownloadAlternative");
    }

    public static void DescribeSecurity(OpenApiDocument document)
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
        {
            ["fixtureBearer"] = new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer" },
            ["fixtureKey"] = new OpenApiSecurityScheme { Type = SecuritySchemeType.ApiKey, In = ParameterLocation.Header, Name = "X-Fixture-Key" }
        };
        foreach (var operation in document.Paths.Values.SelectMany(path => path.Operations?.Values.AsEnumerable() ?? [])
                     .Where(operation => operation.OperationId is "UploadSecure" or "DownloadSecure"))
        {
            operation.Security = [new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("fixtureBearer", document)] = [],
                [new OpenApiSecuritySchemeReference("fixtureKey", document)] = []
            }];
        }
    }

    public static void Describe(OpenApiOperation operation)
    {
        var response = operation.OperationId switch
        {
            "UploadDocument" => Upload(operation, "multipart/form-data", ObjectSchema(["document"], ("document", Binary()))),
            "UploadAttachments" => Upload(operation, "multipart/form-data", ObjectSchema(["attachments"],
                ("attachments", new OpenApiSchema { Type = JsonSchemaType.Array, Items = Binary() }),
                ("cover", Binary()), ("note", Text()))),
            "UploadMetadata" => Upload(operation, "multipart/form-data", ObjectSchema(["metadata", "title"],
                ("document", Binary()), ("metadata", ObjectSchema(["category"], ("category", Text()))), ("title", Text()))),
            "UploadRaw" or "UploadSecure" => Upload(operation, "application/octet-stream", Binary()),
            "SubmitTransferForm" => Upload(operation, "application/x-www-form-urlencoded", ObjectSchema(["message"],
                ("message", Text()), ("tag", new OpenApiSchema { Type = JsonSchemaType.Array, Items = Text() })), reply: "text/plain"),
            "DownloadPdf" or "DownloadSecure" => Content("application/pdf", Binary()),
            "DownloadZip" => Content("application/zip", Binary()),
            "DownloadLargeTransfer" => Content("application/octet-stream", Binary()),
            "DownloadAlternative" => Content("application/pdf", Binary()),
            _ => null
        };
        if (response is null) { return; }
        operation.Responses = new OpenApiResponses { ["200"] = response };
        if (operation.OperationId == "DownloadAlternative")
        {
            response.Content!["text/plain"] = new OpenApiMediaType { Schema = Text() };
        }
        if (operation.OperationId == "DownloadPdf")
        {
            operation.Responses["404"] = Content("application/problem+json", ObjectSchema([], ("detail", Text())));
        }
        if (operation.OperationId is "UploadSecure" or "DownloadSecure")
        {
            operation.Responses["401"] = new OpenApiResponse { Description = "Invalid synthetic credentials." };
        }
        if (operation.OperationId is "UploadDocument" or "UploadMetadata")
        {
            var media = (OpenApiMediaType)operation.RequestBody!.Content!["multipart/form-data"];
            media.Encoding = new Dictionary<string, OpenApiEncoding>
            {
                ["document"] = new() { ContentType = "application/pdf" }
            };
            if (operation.OperationId == "UploadMetadata")
            {
                media.Encoding["metadata"] = new() { ContentType = "application/json" };
            }
        }
    }

    private static bool IsAuthorized(HttpRequest request) => request.Headers.Authorization == "Bearer " + SampleToken &&
        request.Headers["X-Fixture-Key"] == SampleKey;

    private static async Task<IResult> ReadFiles(HttpRequest request, string[] fields, string? requiredFile, CancellationToken token)
    {
        var form = await request.ReadFormAsync(token);
        if (requiredFile is not null && form.Files.GetFiles(requiredFile).Count == 0)
        {
            return Results.Problem("A required specimen file was omitted.", statusCode: 400);
        }
        if (requiredFile is null)
        {
            if (!form.ContainsKey("title") || !form.TryGetValue("metadata", out var metadata))
            {
                return Results.Problem("The title and JSON metadata are required.", statusCode: 400);
            }
            try
            {
                using var json = JsonDocument.Parse(metadata.ToString());
                if (json.RootElement.ValueKind != JsonValueKind.Object ||
                    !json.RootElement.TryGetProperty("category", out var category) || category.ValueKind != JsonValueKind.String)
                {
                    return Results.Problem("The metadata must contain a category.", statusCode: 400);
                }
            }
            catch (JsonException)
            {
                return Results.Problem("The metadata must be JSON.", statusCode: 400);
            }
        }
        var streams = fields.SelectMany(name => form.Files.GetFiles(name)).Select(file => file.OpenReadStream()).ToArray();
        try
        {
            return Results.Ok(await HashAsync(streams, token));
        }
        finally
        {
            foreach (var stream in streams) { await stream.DisposeAsync(); }
        }
    }

    private static async Task<TransferDigest> HashAsync(IEnumerable<Stream> streams, CancellationToken token)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[BlockSize];
        long size = 0;
        foreach (var stream in streams)
        {
            int count;
            while ((count = await stream.ReadAsync(buffer, token)) != 0)
            {
                hash.AppendData(buffer, 0, count);
                size += count;
            }
        }
        return new(size, Convert.ToHexString(hash.GetHashAndReset()));
    }

    private static OpenApiResponse Upload(OpenApiOperation operation, string media, OpenApiSchema body, string reply = "application/json")
    {
        operation.RequestBody = new OpenApiRequestBody
        {
            Required = true, Content = new Dictionary<string, OpenApiMediaType> { [media] = new OpenApiMediaType { Schema = body } }
        };
        return Content(reply, reply == "text/plain" ? Text() : ObjectSchema(["bytes", "sha256"],
            ("bytes", new OpenApiSchema { Type = JsonSchemaType.Integer, Format = "int64" }), ("sha256", Text())));
    }

    private static OpenApiResponse Content(string media, OpenApiSchema schema) => new()
    {
        Description = "Synthetic transfer response.",
        Content = new Dictionary<string, OpenApiMediaType> { [media] = new OpenApiMediaType { Schema = schema } }
    };

    private static OpenApiSchema Text() => new() { Type = JsonSchemaType.String };
    private static OpenApiSchema Binary() => new() { Type = JsonSchemaType.String, Format = "binary" };
    private static OpenApiSchema ObjectSchema(string[] required, params (string Name, OpenApiSchema Schema)[] values) =>
        new()
        {
            Type = JsonSchemaType.Object, Required = new HashSet<string>(required),
            Properties = values.ToDictionary(value => value.Name, value => (IOpenApiSchema)value.Schema)
        };

    private static byte[] CreateZip()
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("sample.txt");
            entry.LastWriteTime = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
            using var content = entry.Open();
            content.Write("Synthetic ZIP payload."u8);
        }
        return stream.ToArray();
    }

    private sealed record TransferDigest(long Bytes, string Sha256);
}
