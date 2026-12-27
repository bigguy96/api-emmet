namespace Sample.UploadMetadata
{
    public static class ApiClient
    {
        public static async global::System.Threading.Tasks.Task<UploadMetadataResponse_6C538978BA8DB16997AE6C559010BDEB> UploadMetadataAsync(
        global::System.Net.Http.HttpClient httpClient,
        UploadMetadataRequestMetadata_36CB1B5E2031F8E93AA0002FBD6E9AE0 metadata,
        string title,
        global::Sample.UploadMetadata.ApiEmmetTransfer.UploadFile document = null,
        global::System.Threading.CancellationToken cancellationToken = default)
        {
            var requestPath = "transfers/metadata";
            UploadMetadataResponse_6C538978BA8DB16997AE6C559010BDEB result;
            using (var request = new global::System.Net.Http.HttpRequestMessage(
                new global::System.Net.Http.HttpMethod("Post".ToUpperInvariant()), "./" + requestPath))
            {
            request.Headers.Accept.Add(global::System.Net.Http.Headers.MediaTypeWithQualityHeaderValue.Parse("application/json"));
            
            string FormatApiFormValue(object value)
            {
                if (value == null) throw new global::System.ArgumentNullException(nameof(value));
                if (value is bool flag) return flag ? "true" : "false";
                if (value is byte[] bytes) return global::System.Convert.ToBase64String(bytes);
                if (value is global::System.DateTimeOffset date) return date.ToString("O", global::System.Globalization.CultureInfo.InvariantCulture);
                if (value is global::System.TimeSpan span) return global::System.Xml.XmlConvert.ToString(span);
                return global::System.Convert.ToString(value, global::System.Globalization.CultureInfo.InvariantCulture);
            }
            void AddApiFilePart(global::System.Net.Http.MultipartFormDataContent form, string field,
                global::Sample.UploadMetadata.ApiEmmetTransfer.UploadFile file, string declaredMedia, bool allowOverride)
            {
                if (file == null) throw new global::System.ArgumentNullException(nameof(file));
                if (string.IsNullOrWhiteSpace(file.FileName) || (file.FileName == "." || file.FileName == "..") ||
                    global::System.Linq.Enumerable.Any(file.FileName, character => char.IsControl(character) ||
                        "/\\:\"<>|?*".IndexOf(character) >= 0) ||
                    file.FileName.EndsWith(".") || file.FileName.EndsWith(" ") || file.FileName.Length > 255)
                {
                    throw new global::System.ArgumentException("Supply a safe basename for the multipart file.");
                }
            
                var media = declaredMedia;
                if (file.ContentType is string chosen)
                {
                    if (global::System.Linq.Enumerable.Any(chosen, character => character < ' ' || character > '~') ||
                        !global::System.Net.Http.Headers.MediaTypeHeaderValue.TryParse(chosen, out var candidate) ||
                        !global::System.Linq.Enumerable.Contains(new string[] { "application/octet-stream", "application/pdf", "application/zip", "image/png", "image/jpeg", "image/gif", "image/webp", "image/tiff", "image/bmp",  }, candidate.MediaType?.ToLowerInvariant()) ||
                        !allowOverride && !candidate.Equals(global::System.Net.Http.Headers.MediaTypeHeaderValue.Parse(declaredMedia)))
                    {
                        throw new global::System.ArgumentException("Select a concrete file media type compatible with the part declaration.");
                    }
            
                    media = candidate.ToString();
                }
            
                if (file.Stream == null) throw new global::System.ArgumentNullException(nameof(file.Stream));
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
            if (document != null)
            {
                AddApiFilePart(apiTransferForm, "document", document,
                    "application/pdf", false);
            }
            {
                var jsonPart = new global::System.Net.Http.StringContent(global::Newtonsoft.Json.JsonConvert.SerializeObject(metadata),
                    global::System.Text.Encoding.UTF8);
                jsonPart.Headers.ContentType = global::System.Net.Http.Headers.MediaTypeHeaderValue.Parse("application/json");
                apiTransferForm.Add(jsonPart, "metadata");
            }
            apiTransferForm.Add(new global::System.Net.Http.StringContent(FormatApiFormValue(title), global::System.Text.Encoding.UTF8), "title");
            using (var response = await httpClient.SendAsync(request,
                global::System.Net.Http.HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
            {
            
            if (!response.IsSuccessStatusCode)
            {
                throw new global::System.Net.Http.HttpRequestException("The API returned an unsuccessful status.");
            }
            
            if (global::System.Linq.Enumerable.Contains(new string[] { "application/octet-stream", "application/pdf", "application/zip", "image/png", "image/jpeg", "image/gif", "image/webp", "image/tiff", "image/bmp",  }, response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant()))
            {
                throw new global::System.Net.Http.HttpRequestException("The API returned binary content for a JSON response.");
            }
            {
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    result = global::Newtonsoft.Json.JsonConvert.DeserializeObject<UploadMetadataResponse_6C538978BA8DB16997AE6C559010BDEB>(
                        await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                    cancellationToken.ThrowIfCancellationRequested();
            if (result == null) throw new global::Newtonsoft.Json.JsonSerializationException("The response body was null.");
            }
                catch (global::System.Exception error) when (!(error is global::System.OperationCanceledException))
                {
                    throw new global::Newtonsoft.Json.JsonSerializationException("The response could not be decoded.");
                }
            }
            }
            }
        
            return result;
        }
    }
    
    public sealed class UploadMetadataRequestMetadata_36CB1B5E2031F8E93AA0002FBD6E9AE0
    {
    [global::Newtonsoft.Json.JsonProperty("category",
            Required = global::Newtonsoft.Json.Required.Always)]
    public string Category { get; set; }
    [global::Newtonsoft.Json.JsonExtensionData]
    public global::System.Collections.Generic.Dictionary<string, global::Newtonsoft.Json.Linq.JToken> AdditionalProperties { get; set; }
    }
    
    public sealed class UploadMetadataResponse_6C538978BA8DB16997AE6C559010BDEB
    {
    [global::Newtonsoft.Json.JsonProperty("bytes",
            Required = global::Newtonsoft.Json.Required.Always)]
    public long Bytes { get; set; }
    [global::Newtonsoft.Json.JsonProperty("sha256",
            Required = global::Newtonsoft.Json.Required.Always)]
    public string Sha256 { get; set; }
    [global::Newtonsoft.Json.JsonExtensionData]
    public global::System.Collections.Generic.Dictionary<string, global::Newtonsoft.Json.Linq.JToken> AdditionalProperties { get; set; }
    }
    
    public static class ApiEmmetTransfer
    {
    public sealed class UploadFile
    {
        public UploadFile(global::System.IO.Stream stream, string fileName, string contentType = null)
        {
            Stream = stream;
            FileName = fileName;
            ContentType = contentType;
        }
        public global::System.IO.Stream Stream { get; }
        public string FileName { get; }
        public string ContentType { get; }
    }
    
    public sealed class ApiEmmetDownload : global::System.IDisposable
    {
        private readonly global::System.Net.Http.HttpResponseMessage response;
        private readonly global::System.Net.Http.HttpClient client;
    
        internal ApiEmmetDownload(global::System.Net.Http.HttpResponseMessage response, global::System.IO.Stream stream,
            global::System.Net.Http.HttpClient client, string mediaType, long? contentLength, string fileName)
        {
            this.response = response;
            this.client = client;
            Stream = stream;
            MediaType = mediaType;
            ContentLength = contentLength;
            FileName = fileName;
        }
    
        public global::System.IO.Stream Stream { get; }
        public string MediaType { get; }
        public long? ContentLength { get; }
        public string FileName { get; }
    
        public void Dispose()
        {
            try { response.Dispose(); }
            finally { client?.Dispose(); }
        }
    }
    internal sealed class ApiEmmetUploadStream : global::System.IO.Stream
    {
        private readonly global::System.IO.Stream source;
        private readonly bool ownsSource;
        internal ApiEmmetUploadStream(global::System.IO.Stream source, bool ownsSource)
        {
            this.source = source;
            this.ownsSource = ownsSource;
        }
        private bool disposed;
        public override bool CanRead => source.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new global::System.NotSupportedException();
        public override long Position { get => throw new global::System.NotSupportedException(); set => throw new global::System.NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => source.Read(buffer, offset, count);
        public override global::System.Threading.Tasks.Task<int> ReadAsync(byte[] buffer, int offset, int count,
            global::System.Threading.CancellationToken cancellationToken) => source.ReadAsync(buffer, offset, count, cancellationToken);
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
}
