namespace ApiEmmet.Core.OpenApi;

public interface IOpenApiParser
{
    Task<OpenApiParseResult> ParseFileAsync(string path, CancellationToken cancellationToken = default);

    Task<OpenApiParseResult> ParseUrlAsync(Uri url, CancellationToken cancellationToken = default);

    /// <summary>Reads from the stream's current position and leaves it open.</summary>
    Task<OpenApiParseResult> ParseAsync(Stream stream, CancellationToken cancellationToken = default);
}
