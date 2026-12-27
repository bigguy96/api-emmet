#nullable enable

namespace Sample.UploadMetadata;

public static class ApiClient
{
private static readonly global::System.Text.Json.JsonSerializerOptions DtoJsonOptions =
        new(global::System.Text.Json.JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = false,
            RespectNullableAnnotations = true
        };

public static async global::System.Threading.Tasks.Task<UploadMetadataResponse_6C538978BA8DB16997AE6C559010BDEB> UploadMetadataAsync(
global::System.Net.Http.HttpClient httpClient,
UploadMetadataRequestMetadata_36CB1B5E2031F8E93AA0002FBD6E9AE0 metadata,
string title,
global::Sample.UploadMetadata.ApiEmmetTransfer.UploadFile? document = null,
global::System.Threading.CancellationToken cancellationToken = default)
{
    var requestPath = "transfers/metadata";
    using var request = new global::System.Net.Http.HttpRequestMessage(
        global::System.Net.Http.HttpMethod.Post, "./" + requestPath);
    request.Headers.Accept.Add(global::System.Net.Http.Headers.MediaTypeWithQualityHeaderValue.Parse("application/json"));
    
    static string FormatApiFormValue(object? value) => value switch
    {
        null => throw new global::System.ArgumentException("A form item cannot be null."),
        bool flag => flag ? "true" : "false",
        byte[] data => global::System.Convert.ToBase64String(data),
        global::System.DateOnly date => date.ToString("yyyy-MM-dd", global::System.Globalization.CultureInfo.InvariantCulture),
        global::System.DateTimeOffset timestamp => timestamp.ToString("O", global::System.Globalization.CultureInfo.InvariantCulture),
        global::System.TimeOnly time => time.ToString("O", global::System.Globalization.CultureInfo.InvariantCulture),
        global::System.TimeSpan duration => global::System.Xml.XmlConvert.ToString(duration),
        global::System.IFormattable number => number.ToString(null, global::System.Globalization.CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };
    static void AddApiFilePart(global::System.Net.Http.MultipartFormDataContent form, string field,
        global::Sample.UploadMetadata.ApiEmmetTransfer.UploadFile file, string declaredMedia, bool allowOverride)
    {
        global::System.ArgumentNullException.ThrowIfNull(file);
        if (string.IsNullOrWhiteSpace(file.FileName) || file.FileName is "." or ".." ||
            global::System.Linq.Enumerable.Any(file.FileName, character => char.IsControl(character) ||
                character is '/' or '\\' or ':' or '"' or '<' or '>' or '|' or '?' or '*') ||
            file.FileName.EndsWith('.') || file.FileName.EndsWith(' ') || file.FileName.Length > 255)
        {
            throw new global::System.ArgumentException("Supply a safe basename for the multipart file.");
        }
    
        var media = declaredMedia;
        if (file.ContentType is { } chosen)
        {
            if (global::System.Linq.Enumerable.Any(chosen, character => character is < ' ' or > '~') ||
                !global::System.Net.Http.Headers.MediaTypeHeaderValue.TryParse(chosen, out var candidate) ||
                candidate.MediaType?.ToLowerInvariant() is not ("application/octet-stream" or "application/pdf" or "application/zip" or "image/png" or "image/jpeg" or "image/gif" or "image/webp" or "image/tiff" or "image/bmp") ||
                !allowOverride && !candidate.Equals(global::System.Net.Http.Headers.MediaTypeHeaderValue.Parse(declaredMedia)))
            {
                throw new global::System.ArgumentException("Select a concrete file media type compatible with the part declaration.");
            }
    
            media = candidate.ToString();
        }
    
        global::System.ArgumentNullException.ThrowIfNull(file.Stream);
        if (!file.Stream.CanRead) { throw new global::System.ArgumentException("The upload stream must be readable."); }
        var part = new global::System.Net.Http.StreamContent(
            new global::Sample.UploadMetadata.ApiEmmetTransfer.ApiEmmetUploadStream(file.Stream, false));
        try
        {
            part.Headers.ContentType = global::System.Net.Http.Headers.MediaTypeHeaderValue.Parse(media);
            form.Add(part, field, file.FileName);
        }
        catch
        {
            part.Dispose();
            throw;
        }
    }
    var apiTransferForm = new global::System.Net.Http.MultipartFormDataContent();
    request.Content = apiTransferForm;
    if (document is not null)
    {
        AddApiFilePart(apiTransferForm, "document", document,
            "application/pdf", false);
    }
    apiTransferForm.Add(global::System.Net.Http.Json.JsonContent.Create(metadata,
        mediaType: global::System.Net.Http.Headers.MediaTypeHeaderValue.Parse("application/json"), options: DtoJsonOptions),
        "metadata");
    apiTransferForm.Add(new global::System.Net.Http.StringContent(FormatApiFormValue(title), global::System.Text.Encoding.UTF8), "title");
    using var response = await httpClient.SendAsync(request,
        global::System.Net.Http.HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
    if (!response.IsSuccessStatusCode)
    {
        throw new global::System.Net.Http.HttpRequestException("The API returned an unsuccessful status.", null, response.StatusCode);
    }
    
    if (response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant()
        is ("application/octet-stream" or "application/pdf" or "application/zip" or "image/png" or "image/jpeg" or "image/gif" or "image/webp" or "image/tiff" or "image/bmp"))
    {
        throw new global::System.Net.Http.HttpRequestException("The API returned binary content for a JSON response.");
    }
    UploadMetadataResponse_6C538978BA8DB16997AE6C559010BDEB result =
    (await global::System.Net.Http.Json.HttpContentJsonExtensions.ReadFromJsonAsync<UploadMetadataResponse_6C538978BA8DB16997AE6C559010BDEB>(
            response.Content, options: DtoJsonOptions, cancellationToken: cancellationToken).ConfigureAwait(false))
        ?? throw new global::System.Text.Json.JsonException("The response body was null.");

    return result;
}
}

public sealed class UploadMetadataRequestMetadata_36CB1B5E2031F8E93AA0002FBD6E9AE0
{
[global::System.Text.Json.Serialization.JsonPropertyName("category")]
public required string Category { get; init; }
[global::System.Text.Json.Serialization.JsonExtensionData]
public global::System.Collections.Generic.Dictionary<string, global::System.Text.Json.JsonElement>? AdditionalProperties { get; init; }
}

public sealed class UploadMetadataResponse_6C538978BA8DB16997AE6C559010BDEB
{
[global::System.Text.Json.Serialization.JsonPropertyName("bytes")]
public required long Bytes { get; init; }
[global::System.Text.Json.Serialization.JsonPropertyName("sha256")]
public required string Sha256 { get; init; }
[global::System.Text.Json.Serialization.JsonExtensionData]
public global::System.Collections.Generic.Dictionary<string, global::System.Text.Json.JsonElement>? AdditionalProperties { get; init; }
}

public static class ApiEmmetTransfer
{
public sealed record UploadFile(global::System.IO.Stream Stream, string FileName, string? ContentType = null);

public sealed class ApiEmmetDownload : global::System.IDisposable
{
    private readonly global::System.Net.Http.HttpResponseMessage response;
    private readonly global::System.Net.Http.HttpClient? client;

    internal ApiEmmetDownload(global::System.Net.Http.HttpResponseMessage response, global::System.IO.Stream stream,
        global::System.Net.Http.HttpClient? client, string? mediaType, long? contentLength, string? fileName)
    {
        this.response = response;
        this.client = client;
        Stream = stream;
        MediaType = mediaType;
        ContentLength = contentLength;
        FileName = fileName;
    }

    public global::System.IO.Stream Stream { get; }
    public string? MediaType { get; }
    public long? ContentLength { get; }
    public string? FileName { get; }

    public void Dispose()
    {
        try { response.Dispose(); }
        finally { client?.Dispose(); }
    }
}
internal sealed class ApiEmmetUploadStream(global::System.IO.Stream source, bool ownsSource) : global::System.IO.Stream
{
    private bool disposed;
    public override bool CanRead => source.CanRead;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new global::System.NotSupportedException();
    public override long Position { get => throw new global::System.NotSupportedException(); set => throw new global::System.NotSupportedException(); }
    public override int Read(byte[] buffer, int offset, int count) => source.Read(buffer, offset, count);
    public override int Read(global::System.Span<byte> buffer) => source.Read(buffer);
    public override global::System.Threading.Tasks.Task<int> ReadAsync(byte[] buffer, int offset, int count,
        global::System.Threading.CancellationToken cancellationToken) => source.ReadAsync(buffer, offset, count, cancellationToken);
    public override global::System.Threading.Tasks.ValueTask<int> ReadAsync(global::System.Memory<byte> buffer,
        global::System.Threading.CancellationToken cancellationToken = default) => source.ReadAsync(buffer, cancellationToken);
    public override void Flush() => throw new global::System.NotSupportedException();
    public override long Seek(long offset, global::System.IO.SeekOrigin origin) => throw new global::System.NotSupportedException();
    public override void SetLength(long value) => throw new global::System.NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new global::System.NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            if (ownsSource) { source.Dispose(); }
        }
        base.Dispose(disposing);
    }
}
}
