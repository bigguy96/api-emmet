using System.Text.Json;
using Microsoft.OpenApi;
using Microsoft.OpenApi.Reader;

namespace ApiEmmet.Core.OpenApi;

public sealed class OpenApiParser(HttpClient? httpClient = null) : IOpenApiParser
{
    private static readonly HttpClient DefaultHttpClient = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        MaxResponseContentBufferSize = 16 * 1024 * 1024
    };

    private readonly HttpClient _httpClient = httpClient ?? DefaultHttpClient;

    public async Task<OpenApiParseResult> ParseFileAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
                bufferSize: 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
            return await ParseStreamAsync(stream, path, DetectFileFormat(path), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failure(path, $"Could not read the OpenAPI file. {exception.Message}");
        }
    }

    public async Task<OpenApiParseResult> ParseUrlAsync(Uri url, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(url);
        cancellationToken.ThrowIfCancellationRequested();
        if (!url.IsAbsoluteUri || url.Scheme is not ("http" or "https") || url.UserInfo.Length != 0)
        {
            return Failure("URL", "An absolute HTTP or HTTPS URL without embedded credentials is required.");
        }

        var source = url.GetLeftPart(UriPartial.Path);
        try
        {
            using var response = await _httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
            if ((int)response.StatusCode is >= 300 and < 400)
                return Failure(source, "Specification redirects are disabled. Supply the final URL explicitly.");
            if (!response.IsSuccessStatusCode)
            {
                return Failure(source, $"Could not download the OpenAPI document (HTTP {(int)response.StatusCode}).");
            }

            var mediaType = response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant();
            var format = mediaType switch
            {
                "application/json" or "text/json" => "json",
                "application/yaml" or "application/x-yaml" or "text/yaml" or "text/x-yaml" => "yaml",
                _ when mediaType?.EndsWith("+json", StringComparison.Ordinal) == true => "json",
                _ when mediaType?.EndsWith("+yaml", StringComparison.Ordinal) == true => "yaml",
                _ => DetectFileFormat(response.RequestMessage?.RequestUri?.AbsolutePath ?? url.AbsolutePath)
            };
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            return await ParseStreamAsync(stream, source, format, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException)
        {
            return Failure(source, "Could not download the OpenAPI document. Check the URL, connection, and response size.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Failure(source, "The OpenAPI download timed out.");
        }
    }

    public Task<OpenApiParseResult> ParseAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return ParseStreamAsync(stream, "stream", null, cancellationToken);
    }

    private static async Task<OpenApiParseResult> ParseStreamAsync(
        Stream stream, string source, string? format, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!stream.CanRead)
        {
            return Failure(source, "The OpenAPI stream is unreadable.");
        }

        var rules = ValidationRuleSet.GetDefaultRuleSet();
        // Effective path parameters are checked after operation-level overrides are applied.
        rules.Remove(OpenApiParameterRules.RequiredMustBeTrueWhenInIsPath.Name);
        rules.Remove(OpenApiParameterRules.PathParameterShouldBeInThePath.Name);
        var settings = new OpenApiReaderSettings
        {
            LeaveStreamOpen = true,
            LoadExternalRefs = false,
            RuleSet = rules
        };
        settings.AddYamlReader();

        try
        {
            var result = await OpenApiDocument.LoadAsync(stream, format, settings, cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            List<OpenApiParseDiagnostic> diagnostics = [];
            if (result.Diagnostic is { } diagnostic)
            {
                diagnostics.AddRange(diagnostic.Errors.Select(error =>
                    new OpenApiParseDiagnostic(OpenApiDiagnosticSeverity.Error, error.Message, error.Pointer)));
                diagnostics.AddRange(diagnostic.Warnings.Select(warning =>
                    new OpenApiParseDiagnostic(OpenApiDiagnosticSeverity.Warning, warning.Message, warning.Pointer)));
            }

            if (result.Document is null && diagnostics.All(item => item.Severity != OpenApiDiagnosticSeverity.Error))
            {
                diagnostics.Add(new(OpenApiDiagnosticSeverity.Error, "The input did not contain an OpenAPI document."));
            }

            OpenApiSpecification? specification = null;
            if (result.Document is { } document && diagnostics.All(item => item.Severity != OpenApiDiagnosticSeverity.Error))
            {
                specification = new OpenApiNormalizer(diagnostics, cancellationToken).Normalize(document);
                if (diagnostics.Any(item => item.Severity == OpenApiDiagnosticSeverity.Error))
                {
                    specification = null;
                }
            }

            return CreateResult(source, specification, diagnostics);
        }
        catch (Exception exception) when (exception is OpenApiException or OpenApiUnsupportedSpecVersionException
            or JsonException or IOException)
        {
            return Failure(source, $"Could not parse the OpenAPI document. {exception.Message}");
        }
    }

    private static string? DetectFileFormat(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".json" => "json",
        ".yaml" or ".yml" => "yaml",
        _ => null
    };

    private static OpenApiParseResult Failure(string source, string message) =>
        CreateResult(source, null, [new(OpenApiDiagnosticSeverity.Error, message)]);

    private static OpenApiParseResult CreateResult(
        string source, OpenApiSpecification? specification, IEnumerable<OpenApiParseDiagnostic> diagnostics) =>
        new(OpenApiDiagnosticRedactor.Redact(source), specification,
            diagnostics.Select(OpenApiDiagnosticRedactor.Redact).ToArray());
}
