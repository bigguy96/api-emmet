using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.Generation;
using ApiEmmet.Core.OpenApi;
using Xunit.Abstractions;

namespace ApiEmmet.UnitTests;

public sealed class FileTransferTests(ITestOutputHelper output)
{
    private const int BlockSize = 16384;
    private static readonly byte[] Block = Enumerable.Range(0, BlockSize).Select(index => (byte)(index % 251)).ToArray();
    private static readonly CSharpCodeGenerator Generator = new();

    [Fact]
    public async Task CompilesLiveOperationsAndTransfersSyntheticFilesByHash()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(120));
        var token = timeout.Token;
        using var process = Process.Start(SampleApiIntegrationTests.SampleStartInfo())!;
        var standardError = process.StandardError.ReadToEndAsync();
        Task<string>? standardOutput = null;
        try
        {
            var root = await SampleApiIntegrationTests.ReadAddressAsync(process, standardError, token);
            standardOutput = process.StandardOutput.ReadToEndAsync();
            using var client = new HttpClient { BaseAddress = root };
            var parsed = await new OpenApiParser(client).ParseUrlAsync(new Uri(root, "openapi/transfers.json"), token);
            Assert.True(parsed.Success, string.Join("\n", parsed.Diagnostics));
            var specification = parsed.Specification!;
            Assert.Equal(11, specification.Operations.Count);
            var api = new NamedApiSpecification("transfer", specification);
            var support = new HashSet<string>(StringComparer.Ordinal);
            List<string> methods = [];
            List<string> combined = [];
            foreach (var operation in specification.Operations)
            {
                var endpoint = new EndpointMatch(api, operation);
                var options = new CSharpGenerationOptions
                {
                    ResponseMediaType = operation.OperationId == "DownloadAlternative" ? "text/plain" : null,
                    IncludeDownloadMetadata = operation.OperationId == "DownloadPdf"
                };
                var method = Require(await Generator.GenerateAsync(endpoint, "csharp-service", options, token));
                var inline = Require(await Generator.GenerateAsync(endpoint, "csharp-inline", options, token));
                methods.Add(method.Code!);
                methods.Add(InlineVersion(method.Code!, inline.Code!));
                if (method.SupportFile is { } file) { support.Add(file.Code); }
                var dto = await new CSharpDtoGenerator().GenerateMethodAsync(endpoint,
                    new($"Tests.Transfer{combined.Count}"), methodOptions: options, cancellationToken: token);
                Assert.True(dto.Success, string.Join("\n", dto.Diagnostics));
                combined.Add(Assert.Single(dto.Files).Code);
            }
            await ProfileTests.VerifyLegacyAsync(specification);
            Assert.Single(support);
            using var withDtos = CSharpCodeGeneratorTests.CompileDocuments(combined);
            using var code = CSharpCodeGeneratorTests.Compile(string.Join("\n", methods), companions: support.ToArray());
            var startMemory = Environment.WorkingSet;
            using var sampling = new CancellationTokenSource();
            var samples = TrackWorkingSetAsync(startMemory, sampling.Token);
            const int uploadBytes = 8 * 1024 * 1024;
            using var upload = new PatternStream(uploadBytes);
            using var received = new HashSink();
            try
            {
                var uploaded = Assert.IsType<JsonElement>(await Invoke(code, "UploadRawAsync",
                    new() { ["httpClient"] = client, ["body"] = upload, ["cancellationToken"] = token }));
                Assert.Equal(uploadBytes, uploaded.GetProperty("bytes").GetInt64());
                Assert.Equal(ExpectedHash(uploadBytes), uploaded.GetProperty("sha256").GetString());
                Assert.True(upload.CanRead);
                await Invoke(code, "DownloadLargeTransferAsync",
                    new() { ["httpClient"] = client, ["downloadDestination"] = received, ["cancellationToken"] = token });
            }
            finally
            {
                sampling.Cancel();
                var endMemory = Environment.WorkingSet;
                var peak = Math.Max(await samples, endMemory);
                output.WriteLine($"File transfer working set (test process, sampled every 10 ms) before={startMemory}, peak={peak}, after={endMemory} bytes");
            }
            Assert.Equal(32L * 1024 * 1024, received.Count);
            Assert.Equal(ExpectedHash(received.Count), received.Digest());
            Assert.True(received.CanWrite);

            var uploadType = code.Assembly.GetType("ApiEmmet.Transfer.ApiEmmetTransfer+UploadFile", true)!;
            byte[] contents = "%PDF sample upload"u8.ToArray();
            using var document = new MemoryStream(contents);
            var fileInput = Activator.CreateInstance(uploadType, document, "specimen.pdf", "application/pdf");
            var posted = Assert.IsType<JsonElement>(await Invoke(code, "UploadDocumentAsync",
                new() { ["httpClient"] = client, ["document"] = fileInput, ["cancellationToken"] = token }));
            Assert.Equal(Convert.ToHexString(SHA256.HashData(contents)), posted.GetProperty("sha256").GetString());
            using var firstAttachment = new MemoryStream("left"u8.ToArray());
            using var secondAttachment = new MemoryStream("right"u8.ToArray());
            using var cover = new MemoryStream("cover"u8.ToArray());
            var attachments = Array.CreateInstance(uploadType, 2);
            attachments.SetValue(Activator.CreateInstance(uploadType, firstAttachment, "left.pdf", "application/pdf"), 0);
            attachments.SetValue(Activator.CreateInstance(uploadType, secondAttachment, "right.png", "image/png"), 1);
            var multi = Assert.IsType<JsonElement>(await Invoke(code, "UploadAttachmentsAsync",
                new() { ["httpClient"] = client, ["attachments"] = attachments,
                    ["cover"] = Activator.CreateInstance(uploadType, cover, "cover.pdf", "application/pdf") }));
            Assert.Equal(Convert.ToHexString(SHA256.HashData("leftrightcover"u8)), multi.GetProperty("sha256").GetString());
            using var jsonPart = JsonDocument.Parse("""{"category":"synthetic"}""");
            var metadataOnly = Assert.IsType<JsonElement>(await Invoke(code, "UploadMetadataAsync",
                new() { ["httpClient"] = client, ["metadata"] = jsonPart.RootElement, ["title"] = "Synthetic metadata" }));
            Assert.Equal(0, metadataOnly.GetProperty("bytes").GetInt64());

            using var pdf = new MemoryStream();
            var metadata = Assert.IsType<ValueTuple<string?, long?, string?>>(await Invoke(code, "DownloadPdfAsync",
                new() { ["httpClient"] = client, ["downloadDestination"] = pdf, ["cancellationToken"] = token }));
            Assert.Equal("application/pdf", metadata.Item1);
            Assert.Equal("sample.pdf", metadata.Item3);
            Assert.Equal(pdf.Length, metadata.Item2);
            Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdf.ToArray()));
            var missing = await Assert.ThrowsAsync<HttpRequestException>(() => Invoke(code, "DownloadPdfAsync",
                new() { ["httpClient"] = client, ["downloadDestination"] = pdf, ["missing"] = true, ["cancellationToken"] = token }));
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

            var acknowledgement = await Invoke(code, "SubmitTransferFormAsync",
                new() { ["httpClient"] = client, ["message"] = "a & b", ["tag"] = new[] { "x+y", "another" } });
            Assert.Equal("a & b|x+y|another", acknowledgement);
            Assert.Equal("Synthetic status", await Invoke(code, "DownloadAlternativeAsync", new() { ["httpClient"] = client }));
            using var secure = new MemoryStream();
            Func<HttpRequestMessage, CancellationToken, ValueTask> authenticate = (request, _) =>
            {
                request.Headers.Authorization = new("Bearer", "synthetic-transfer-token");
                request.Headers.Add("X-Fixture-Key", "synthetic-transfer-key");
                return ValueTask.CompletedTask;
            };
            await Invoke(code, "DownloadSecureAsync",
                new() { ["httpClient"] = client, ["downloadDestination"] = secure, ["authenticate"] = authenticate });
            Assert.Equal(SHA256.HashData(pdf.ToArray()), SHA256.HashData(secure.ToArray()));
            using var secureSource = new MemoryStream("authenticated sample"u8.ToArray());
            var secureUploaded = Assert.IsType<JsonElement>(await Invoke(code, "UploadSecureAsync",
                new() { ["httpClient"] = client, ["body"] = secureSource, ["authenticate"] = authenticate }));
            Assert.Equal(Convert.ToHexString(SHA256.HashData("authenticated sample"u8)), secureUploaded.GetProperty("sha256").GetString());
            using var zip = new MemoryStream();
            await Invoke(code, "DownloadZipAsync", new() { ["httpClient"] = client, ["downloadDestination"] = zip });
            using var archive = new System.IO.Compression.ZipArchive(zip);
            using var zipPayload = new MemoryStream();
            using var entry = Assert.Single(archive.Entries).Open();
            await entry.CopyToAsync(zipPayload, token);
            Assert.Equal(SHA256.HashData("Synthetic ZIP payload."u8), SHA256.HashData(zipPayload.ToArray()));
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill();
                await process.WaitForExitAsync();
            }
            await standardError;
            if (standardOutput is not null) { await standardOutput; }
        }
    }

    [Fact]
    public async Task SendsMultipartFieldsWithSafeNamesAndOwnership()
    {
        var spec = await ParseAsync(Multipart);
        var endpoint = new EndpointMatch(new("mock", spec), Assert.Single(spec.Operations));
        var generated = Require(await Generator.GenerateAsync(endpoint));
        Assert.DoesNotContain("synthetic-secret", generated.Code);
        using var compiled = CSharpCodeGeneratorTests.Compile(generated.Code!, companions: [generated.SupportFile!.Code]);
        using var client = Client(async (request, token) =>
        {
            var parts = Assert.IsType<MultipartFormDataContent>(request.Content);
            Assert.Contains(parts.Headers.ContentType!.Parameters, parameter => parameter.Name == "boundary");
            var values = parts.Select(part => (Field: part.Headers.ContentDisposition!.Name!.Trim('"'), Part: part)).ToArray();
            var files = values.Where(value => value.Field == "scan-file").Select(value => value.Part).ToArray();
            Assert.Equal(2, files.Length);
            Assert.All(files, file => Assert.Equal("application/pdf", file.Headers.ContentType!.MediaType));
            Assert.Empty(await files[0].ReadAsByteArrayAsync(token));
            Assert.Equal(21, (await files[1].ReadAsByteArrayAsync(token)).Length);
            Assert.Equal("1.5", await Assert.Single(values, value => value.Field == "copies").Part.ReadAsStringAsync(token));
            var meta = Assert.Single(values, value => value.Field == "meta").Part;
            Assert.Equal("application/json", meta.Headers.ContentType!.MediaType);
            Assert.Equal("""{"label":"kept"}""", await meta.ReadAsStringAsync(token));
            Assert.DoesNotContain(values, value => value.Field == "optional-file");
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        using var first = new PatternStream(0);
        using var second = new PatternStream(21);
        var uploadType = compiled.Assembly.GetType("ApiEmmet.Transfer.ApiEmmetTransfer+UploadFile", true)!;
        var files = Arrange("safe.pdf");
        var metadata = JsonDocument.Parse("""{"label":"kept"}""");
        using (metadata)
        {
            var args = new Dictionary<string, object?>
            {
                ["httpClient"] = client, ["scanFile"] = files, ["meta"] = metadata.RootElement, ["copies"] = 1.5
            };
            await Invoke(compiled, "UploadScanAsync", args);
            Assert.True(first.CanRead);
            Assert.True(second.CanRead);
            args["scanFile"] = Arrange("../bad.pdf");
            await Assert.ThrowsAsync<ArgumentException>(() => Invoke(compiled, "UploadScanAsync", args));
            args["scanFile"] = Arrange("bad\r\nInjected.pdf");
            await Assert.ThrowsAsync<ArgumentException>(() => Invoke(compiled, "UploadScanAsync", args));
        }

        var owned = Require(await Generator.GenerateAsync(endpoint, options: new() { StreamOwnership = TransferStreamOwnership.Transfer }));
        using var transferred = CSharpCodeGeneratorTests.Compile(owned.Code!, companions: [owned.SupportFile!.Code]);
        var ownedType = transferred.Assembly.GetType("ApiEmmet.Transfer.ApiEmmetTransfer+UploadFile", true)!;
        using var source = new PatternStream(5);
        using var mock = Client(async (request, token) =>
        {
            await request.Content!.CopyToAsync(Stream.Null, token);
            return new(HttpStatusCode.NoContent);
        });
        var ownedFiles = Array.CreateInstance(ownedType, 1);
        ownedFiles.SetValue(Activator.CreateInstance(ownedType, source, "safe.pdf", null), 0);
        using var ownedMetadata = JsonDocument.Parse("{}");
        await Invoke(transferred, "UploadScanAsync", new()
        {
            ["httpClient"] = mock, ["scanFile"] = ownedFiles, ["meta"] = ownedMetadata.RootElement, ["copies"] = 0.0
        });
        Assert.False(source.CanRead);

        Array Arrange(string name)
        {
            var array = Array.CreateInstance(uploadType, 2);
            array.SetValue(Activator.CreateInstance(uploadType, first, name, null), 0);
            array.SetValue(Activator.CreateInstance(uploadType, second, "safe2.pdf", null), 1);
            return array;
        }
    }

    [Fact]
    public async Task HandlesMediaSelectionCancellationPartialFailureAndOwnedLifetime()
    {
        var spec = await ParseAsync(BinaryReply);
        var unsafeMedia = new MediaTypeResolver(spec.Schemas).Describe(
            new("application/octet-stream; token=synthetic-transfer-secret", null), request: false);
        Assert.False(unsafeMedia.Supported);
        Assert.DoesNotContain("synthetic-transfer-secret", unsafeMedia.ContentType);
        var endpoint = new EndpointMatch(new("mock", spec), Assert.Single(spec.Operations));
        Assert.Contains("Select", Assert.Single((await Generator.GenerateAsync(endpoint)).Diagnostics).Message);
        var options = new CSharpGenerationOptions { ResponseMediaType = "application/octet-stream", IncludeDownloadMetadata = true };
        var code = Require(await Generator.GenerateAsync(endpoint, options: options));
        using var compiled = CSharpCodeGeneratorTests.Compile(code.Code!);
        using var destination = new MemoryStream();
        using var bad = Client((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent("unexpected", Encoding.UTF8, "application/json") }));
        await Assert.ThrowsAsync<HttpRequestException>(() => Invoke(compiled, "FetchAsync",
            new() { ["httpClient"] = bad, ["downloadDestination"] = destination }));
        Assert.Equal(0, destination.Length);

        using var cancel = new CancellationTokenSource();
        using var partial = Client((_, _) => Task.FromResult(Reply(new PatternStream(8192, failAfterFirst: true))));
        await Assert.ThrowsAsync<HttpRequestException>(() => Invoke(compiled, "FetchAsync",
            new() { ["httpClient"] = partial, ["downloadDestination"] = destination }));
        Assert.True(destination.Length > 0);
        Assert.True(destination.CanWrite);

        using var cancellable = Client((_, _) => Task.FromResult(Reply(
            new PatternStream(8192, stop: cancel.Cancel))));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Invoke(compiled, "FetchAsync",
            new() { ["httpClient"] = cancellable, ["downloadDestination"] = destination, ["cancellationToken"] = cancel.Token }));
        Assert.True(destination.CanWrite);

        var owned = Require(await Generator.GenerateAsync(endpoint, options: options with { DownloadStrategy = DownloadStrategy.Owned }));
        using var compiledOwned = CSharpCodeGeneratorTests.Compile(owned.Code!, companions: [owned.SupportFile!.Code]);
        using var source = new PatternStream(15);
        using var download = Client((_, _) =>
        {
            var reply = Reply(source);
            reply.Content.Headers.ContentDisposition = new("attachment") { FileNameStar = "../danger.bin" };
            return Task.FromResult(reply);
        });
        var result = await Invoke(compiledOwned, "FetchAsync", new() { ["httpClient"] = download });
        Assert.NotNull(result);
        Assert.Null(result.GetType().GetProperty("FileName")!.GetValue(result));
        var exposed = (Stream)result.GetType().GetProperty("Stream")!.GetValue(result)!;
        Assert.Equal(15, await exposed.ReadAsync(new byte[20]));
        ((IDisposable)result).Dispose();
        Assert.False(source.CanRead);
    }

    [Fact]
    public async Task HandlesOptionalTextBodiesAndKeepsBase64JsonOutsideRawTransfers()
    {
        const string spec = """
            openapi: 3.1.0
            info: { title: Note Store, version: '1' }
            paths:
              /note:
                post:
                  operationId: WriteNote
                  requestBody:
                    content:
                      text/plain:
                        schema: { type: string }
                  responses:
                    '200':
                      description: Acknowledged
                      content:
                        text/plain:
                          schema: { type: string }
            components:
              schemas:
                Attachment:
                  type: object
                  properties:
                    data: { type: string, contentEncoding: base64, contentMediaType: application/pdf }
            """;
        var document = await ParseAsync(spec);
        var endpoint = new EndpointMatch(new("notes", document), Assert.Single(document.Operations));
        var dto = await new CSharpDtoGenerator().GenerateSchemaAsync(document, "Attachment");
        var file = Assert.Single(dto.Files);
        Assert.Contains("byte[]? Data", file.Code);
        var result = Require(await Generator.GenerateAsync(endpoint));
        Assert.Null(result.SupportFile);
        using var compiled = CSharpCodeGeneratorTests.Compile(result.Code!);
        using var client = Client(async (request, token) =>
        {
            var text = request.Content is null ? "(empty)" : await request.Content.ReadAsStringAsync(token);
            return new(HttpStatusCode.OK) { Content = new StringContent(text, Encoding.UTF8, "text/plain") };
        });
        Assert.Equal("(empty)", await Invoke(compiled, "WriteNoteAsync", new() { ["httpClient"] = client }));
        Assert.Equal("écriture", await Invoke(compiled, "WriteNoteAsync", new() { ["httpClient"] = client, ["body"] = "écriture" }));
        var bad = await Generator.GenerateAsync(endpoint, options: new() { RequestMediaType = "application/octet-stream" });
        Assert.Contains("media type is not declared", Assert.Single(bad.Diagnostics).Message);
        var nested = await ParseAsync(Multipart.Replace("multipart/form-data", "application/x-www-form-urlencoded",
            StringComparison.Ordinal));
        var incompatible = await Generator.GenerateAsync(new(new("mock", nested), Assert.Single(nested.Operations)));
        Assert.Contains("multipart/form-data", Assert.Single(incompatible.Diagnostics).Message);

        var jsonSpec = await ParseAsync(spec.Replace("text/plain", "application/json", StringComparison.Ordinal));
        var json = Require(await Generator.GenerateAsync(new(new("json", jsonSpec), Assert.Single(jsonSpec.Operations))));
        using var jsonCode = CSharpCodeGeneratorTests.Compile(json.Code!);
        using var actualBinary = Client((_, _) => Task.FromResult(Reply(new PatternStream(5))));
        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            Invoke(jsonCode, "WriteNoteAsync", new() { ["httpClient"] = actualBinary }));
        Assert.Contains("binary content", error.Message);
    }

    private static HttpResponseMessage Reply(Stream body) => new(HttpStatusCode.OK)
    {
        Content = new StreamContent(body) { Headers = { ContentType = new("application/octet-stream") } }
    };

    private static async Task<long> TrackWorkingSetAsync(long initial, CancellationToken token)
    {
        var peak = initial;
        try
        {
            while (true)
            {
                await Task.Delay(10, token);
                peak = Math.Max(peak, Environment.WorkingSet);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return peak;
        }
    }

    private static HttpClient Client(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) =>
        new(new Handler(send)) { BaseAddress = new("https://example.invalid/") };

    private static async Task<object?> Invoke(CSharpCodeGeneratorTests.CompiledCode compiled, string name,
        Dictionary<string, object?> values)
    {
        var method = compiled.Assembly.GetType("GeneratedClient")!.GetMethod(name)!;
        var args = method.GetParameters().Select(parameter =>
            values.TryGetValue(parameter.Name!, out var value) ? value : parameter.DefaultValue).ToArray();
        try
        {
            var task = (Task)method.Invoke(null, args)!;
            await task;
            return method.ReturnType.GetProperty("Result")?.GetValue(task);
        }
        catch (TargetInvocationException exception) when (exception.InnerException is { } cause)
        {
            ExceptionDispatchInfo.Throw(cause);
            throw;
        }
    }

    internal static string InlineVersion(string method, string snippet)
    {
        var signature = method[..method.IndexOf("\n{", StringComparison.Ordinal)];
        return signature.Replace("Async(", "InlineAsync(", StringComparison.Ordinal) + "\n{\n" + snippet +
            (signature.Contains("Task<", StringComparison.Ordinal) ? "return result;\n}" : "}");
    }

    private static CodeGenerationResult Require(CodeGenerationResult result)
    {
        Assert.True(result.Success, string.Join("\n", result.Diagnostics));
        return result;
    }

    private static async Task<OpenApiSpecification> ParseAsync(string source)
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes(source));
        var result = await new OpenApiParser().ParseAsync(content);
        Assert.True(result.Success, string.Join("\n", result.Diagnostics));
        return result.Specification!;
    }

    private static string ExpectedHash(long length)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        while (length > 0)
        {
            var take = (int)Math.Min(length, Block.Length);
            hash.AppendData(Block, 0, take);
            length -= take;
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }

    private sealed class PatternStream(long length, bool failAfterFirst = false, Action? stop = null) : Stream
    {
        private long offset;
        private bool disposed;
        public override bool CanRead => !disposed;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));
        public override int Read(Span<byte> buffer)
        {
            if (failAfterFirst && offset > 0) { throw new IOException("synthetic failure"); }
            var count = (int)Math.Min(Math.Min(buffer.Length, length - offset), stop is null && !failAfterFirst ? BlockSize : 1024);
            for (var index = 0; index < count; index++) { buffer[index] = Block[(int)((offset + index) % BlockSize)]; }
            offset += count;
            if (offset > 0) { stop?.Invoke(); }
            return count;
        }
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(Read(buffer.Span));
        }
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { disposed = true; base.Dispose(disposing); }
    }

    private sealed class HashSink : Stream
    {
        private readonly IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        public long Count { get; private set; }
        public string Digest() => Convert.ToHexString(hash.GetHashAndReset());
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));
        public override void Write(ReadOnlySpan<byte> data) { hash.AppendData(data); Count += data.Length; }
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Write(buffer.Span);
            return ValueTask.CompletedTask;
        }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { if (disposing) { hash.Dispose(); } base.Dispose(disposing); }
    }

    private const string Multipart = """
        openapi: 3.1.0
        info: { title: Scan Registry, version: '1' }
        paths:
          /scans:
            post:
              operationId: UploadScan
              requestBody:
                required: true
                content:
                  multipart/form-data:
                    schema:
                      type: object
                      required: [scan-file, meta, copies]
                      properties:
                        scan-file: { type: array, items: { contentMediaType: application/pdf } }
                        optional-file: { type: string, format: binary }
                        meta: { type: object, properties: { label: {type: string} } }
                        copies: { type: number }
                    encoding:
                      scan-file: { contentType: application/pdf }
                      meta: { contentType: application/json }
              responses: { '204': {description: Stored} }
        """;

    private const string BinaryReply = """
        openapi: 3.1.0
        info: { title: Export Service, version: '1' }
        paths:
          /export:
            get:
              operationId: Fetch
              responses:
                '200':
                  description: Export
                  content:
                    application/octet-stream: {}
                    text/plain: { schema: { type: string } }
                '204': {description: Empty}
                '404':
                  description: Missing
                  content: { application/problem+json: {} }
        """;
}
