using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.Server;

internal sealed record SpecificationSource(string? Path, Uri? Url)
{
    public string Kind => Url is null ? "file" : "url";
}

internal sealed class SpecificationLoader(ServerOptions options, IOpenApiParser parser, HttpClient client)
{
    public SpecificationSource GetSource(ApiLoadRequest request)
    {
        if ((request.Path is null) == (request.Url is null))
        {
            throw RpcErrors.Invalid("Supply exactly one of path or url.");
        }

        if (request.Path is { } path)
        {
            if (string.IsNullOrWhiteSpace(path) || IsNetworkPath(path) ||
                path.StartsWith("file:", StringComparison.OrdinalIgnoreCase) || path.Contains("://", StringComparison.Ordinal))
            {
                throw RpcErrors.Invalid("Supply a local filesystem path.");
            }

            try
            {
                var fullPath = Path.GetFullPath(path);
                if (IsNetworkPath(fullPath))
                {
                    throw RpcErrors.Invalid("Network and device paths are not accepted.");
                }

                return new(fullPath, null);
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or IOException)
            {
                throw RpcErrors.Invalid("The specification path is invalid.");
            }
        }

        if (!options.AllowRemote)
        {
            throw RpcErrors.Failure("remoteDisabled", "Start the server with --allow-remote to load an HTTPS URL.");
        }

        if (!Uri.TryCreate(request.Url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            uri.UserInfo.Length != 0 || !uri.IsWellFormedOriginalString() || request.Url!.IndexOfAny(['?', '#']) >= 0)
        {
            throw RpcErrors.Failure("remoteUrlRejected",
                "Supply an absolute HTTPS URL without user information, a query string, or a fragment.");
        }

        return new(null, uri);
    }

    public async Task<OpenApiParseResult> LoadAsync(SpecificationSource source, CancellationToken token)
    {
        using var content = source.Url is { } url
            ? await DownloadAsync(url, token).ConfigureAwait(false)
            : await ReadFileAsync(source.Path!, token).ConfigureAwait(false);
        return await parser.ParseAsync(content, token).ConfigureAwait(false);
    }

    private async Task<MemoryStream> ReadFileAsync(string path, CancellationToken token)
    {
        try
        {
            await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
                bufferSize: 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
            if (!file.CanSeek)
            {
                throw RpcErrors.Failure("sourceUnreadable", "The specification must be a regular file.");
            }

            CheckSize(file.Length);
            return await ReadBoundedAsync(file, token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw RpcErrors.Failure("sourceUnreadable", "Could not read the local specification. Check the path and permissions.");
        }
    }

    private async Task<MemoryStream> DownloadAsync(Uri uri, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.HttpTimeoutSeconds));
        try
        {
            using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                .ConfigureAwait(false);
            var status = (int)response.StatusCode;
            if (status is >= 300 and < 400)
            {
                throw RpcErrors.Failure("redirectRejected", "Remote specification redirects are disabled.");
            }

            if (!response.IsSuccessStatusCode)
            {
                throw RpcErrors.Failure("downloadFailed", $"The specification server returned HTTP {status}.");
            }

            CheckSize(response.Content.Headers.ContentLength);
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            return await ReadBoundedAsync(stream, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw RpcErrors.Failure("downloadTimeout", "The remote specification download timed out.");
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            throw RpcErrors.Failure("downloadFailed", "Could not download the specification over HTTPS.");
        }
    }

    private async Task<MemoryStream> ReadBoundedAsync(Stream source, CancellationToken token)
    {
        var output = new MemoryStream();
        try
        {
            var buffer = new byte[Math.Min(options.MaxSpecificationBytes, 64 * 1024)];
            int read;
            while ((read = await source.ReadAsync(buffer, token).ConfigureAwait(false)) != 0)
            {
                CheckSize(output.Length + read);
                await output.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
            }

            output.Position = 0;
            return output;
        }
        catch
        {
            output.Dispose();
            throw;
        }
    }

    private void CheckSize(long? bytes)
    {
        if (bytes > options.MaxSpecificationBytes)
        {
            throw RpcErrors.Failure("specificationTooLarge",
                $"The specification exceeds the configured limit of {options.MaxSpecificationBytes} bytes.");
        }
    }

    private static bool IsNetworkPath(string path) =>
        path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal);
}
