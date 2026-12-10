# Generate streaming file downloads

Binary downloads default to copying the response body into a stream provided by the caller. The response is read with `ResponseHeadersRead`. Request status and the declared response media type are checked before copying. JSON and text error responses produce a status exception without reading an arbitrary error payload.

~~~powershell
dotnet run --project src/ApiEmmet.Cli -- expand --spec http://localhost:5000/openapi/transfers.json api:GET:DownloadPdf --with-dtos --download-metadata
dotnet run --project src/ApiEmmet.Cli -- expand --spec http://localhost:5000/openapi/transfers.json api:GET:DownloadLargeTransfer --with-dtos
dotnet run --project src/ApiEmmet.Cli -- expand --spec http://localhost:5000/openapi/transfers.json api:GET:DownloadSecure --with-dtos --download Owned --auth CredentialProvider
~~~

## Copy to a destination supplied by the application

~~~csharp
await using var destination = new FileStream(pathFromApplication, FileMode.CreateNew, FileAccess.Write);
var metadata = await ApiClient.DownloadPdfAsync(httpClient, destination, cancellationToken: cancellationToken);
~~~

The generated method leaves the destination open. It has no filename-based filesystem behavior. A 204 or other declared empty success writes zero bytes. With `--download-metadata`, binary output can include the content type, length, and a sanitized suggested basename. Treat those values as untrusted metadata. Choose the destination path and overwrite policy in the application.

The same workflow is suitable for a large file. Pass a writable stream that stores or processes chunks instead of accumulating them in a memory buffer. After cancellation or a read or write failure, the destination can contain a partial transfer. If an application needs atomic publication, write to an application-owned temporary location, validate the result, then move it into place.

## Own a streaming result

`--download Owned` returns a disposable result containing an open stream. It owns the response and its content stream. It also owns the isolated client when the generated credential-provider strategy is selected. For other strategies the caller retains its `HttpClient`.

~~~csharp
using var result = await ApiClient.DownloadSecureAsync(apiBaseAddress, getCredential, cancellationToken);
await result.Stream.CopyToAsync(destination, cancellationToken);
~~~

Pass a cancellation token both to the generated method and to subsequent stream reads or copies. Size limits, content inspection, integrity checks, malware scanning, and storage remain application policies. See the [validation report](file-transfer-validation-report.md) for measured synthetic transfer results.
