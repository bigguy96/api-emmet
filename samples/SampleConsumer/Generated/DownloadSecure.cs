#nullable enable

namespace Sample.DownloadSecure;

public static class ApiClient
{
public static async global::System.Threading.Tasks.Task DownloadSecureAsync(
global::System.Net.Http.HttpClient httpClient,
global::System.IO.Stream downloadDestination,
global::System.Func<global::System.Net.Http.HttpRequestMessage, global::System.Threading.CancellationToken, global::System.Threading.Tasks.ValueTask> authenticate,
global::System.Threading.CancellationToken cancellationToken = default)
{
    global::System.ArgumentNullException.ThrowIfNull(downloadDestination);
    if (!downloadDestination.CanWrite) { throw new global::System.ArgumentException("The download destination must be writable."); }
    var requestPath = "transfers/secure";
    using var request = new global::System.Net.Http.HttpRequestMessage(
        global::System.Net.Http.HttpMethod.Get, "./" + requestPath);
    request.Headers.Accept.Add(global::System.Net.Http.Headers.MediaTypeWithQualityHeaderValue.Parse("application/pdf"));
    global::System.ArgumentNullException.ThrowIfNull(authenticate);
    await authenticate(request, cancellationToken).ConfigureAwait(false);
    using var response = await httpClient.SendAsync(request,
        global::System.Net.Http.HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
    if (!response.IsSuccessStatusCode)
    {
        throw new global::System.Net.Http.HttpRequestException("The API returned an unsuccessful status.", null, response.StatusCode);
    }
    
    var apiResponseType = response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant();
    if (apiResponseType is not ("application/pdf"))
    {
        throw new global::System.Net.Http.HttpRequestException("The API returned an undeclared response media type.");
    }
    try
    {
    await response.Content.CopyToAsync(downloadDestination, cancellationToken).ConfigureAwait(false);
    }
    catch (global::System.OperationCanceledException) when (cancellationToken.IsCancellationRequested)
    {
        throw new global::System.OperationCanceledException(cancellationToken);
    }
    catch (global::System.Exception exception) when (exception is global::System.IO.IOException or
        global::System.Net.Http.HttpRequestException or global::System.InvalidOperationException)
    {
        throw new global::System.Net.Http.HttpRequestException("The response transfer failed.");
    }
}
}
