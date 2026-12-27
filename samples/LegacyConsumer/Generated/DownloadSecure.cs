namespace Sample.DownloadSecure
{
    public static class ApiClient
    {
        public static async global::System.Threading.Tasks.Task DownloadSecureAsync(
        global::System.Net.Http.HttpClient httpClient,
        global::System.IO.Stream downloadDestination,
        global::System.Func<global::System.Net.Http.HttpRequestMessage, global::System.Threading.CancellationToken, global::System.Threading.Tasks.Task> authenticate,
        global::System.Threading.CancellationToken cancellationToken = default)
        {
            if (downloadDestination == null) throw new global::System.ArgumentNullException(nameof(downloadDestination));
            if (!downloadDestination.CanWrite) { throw new global::System.ArgumentException("The download destination must be writable."); }
            var requestPath = "transfers/secure";
            using (var request = new global::System.Net.Http.HttpRequestMessage(
                new global::System.Net.Http.HttpMethod("Get".ToUpperInvariant()), "./" + requestPath))
            {
            request.Headers.Accept.Add(global::System.Net.Http.Headers.MediaTypeWithQualityHeaderValue.Parse("application/pdf"));
            if (authenticate == null) throw new global::System.ArgumentNullException(nameof(authenticate));
            await authenticate(request, cancellationToken).ConfigureAwait(false);
            using (var response = await httpClient.SendAsync(request,
                global::System.Net.Http.HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
            {
            
            if (!response.IsSuccessStatusCode)
            {
                throw new global::System.Net.Http.HttpRequestException("The API returned an unsuccessful status.");
            }
            
            var apiResponseType = response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant();
            if (!global::System.Linq.Enumerable.Contains(new string[] { "application/pdf",  }, apiResponseType))
            {
                throw new global::System.Net.Http.HttpRequestException("The API returned an undeclared response media type.");
            }
            try
            {
            var apiDownloadStream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
                await apiDownloadStream.CopyToAsync(downloadDestination, 81920, cancellationToken).ConfigureAwait(false);
            }
            catch (global::System.OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw new global::System.OperationCanceledException(cancellationToken);
            }
            catch (global::System.Exception exception) when (exception is global::System.IO.IOException || exception is global::System.Net.Http.HttpRequestException || exception is global::System.InvalidOperationException)
            {
                throw new global::System.Net.Http.HttpRequestException("The response transfer failed.");
            }
            }
            }
        }
    }
}
