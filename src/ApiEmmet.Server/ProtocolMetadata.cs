using System.Text.Json;
using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.Generation;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.Server;

internal static class ProtocolMetadata
{
    public static EndpointIdentity Identity(EndpointMatch endpoint) =>
        new(endpoint.Api.Name, endpoint.Operation.Method.Method, endpoint.Operation.Path, endpoint.Operation.OperationId);

    public static EndpointSummary Summarize(
        EndpointMatch endpoint, CSharpCodeGenerator generator, CancellationToken token, CSharpGenerationOptions? options = null)
    {
        token.ThrowIfCancellationRequested();
        var reason = generator.CheckSupport(endpoint, options);
        var operation = endpoint.Operation;
        var media = new MediaTypeResolver(endpoint.Api.Specification.Schemas);
        var upload = operation.RequestBody?.Content.Any(item =>
        {
            var capability = media.Describe(item, request: true);
            return capability.Supported && (capability.Kind == ApiMediaKind.Binary || capability.Fields.Any(part => part.Kind == "file"));
        }) == true;
        var download = operation.Responses.Where(response => MediaTypeResolver.IsSuccess(response.StatusCode))
            .SelectMany(response => response.Content).Any(item =>
                media.Describe(item, request: false) is { Supported: true, Kind: ApiMediaKind.Binary });
        return new(Identity(endpoint), endpoint.Operation.Summary, endpoint.Operation.Tags,
            new(reason is null, reason is null ? [] : [Diagnostic(reason)]), upload, download);
    }

    public static EndpointInspectResponse Inspect(
        EndpointMatch endpoint, CSharpCodeGenerator generator, CancellationToken token)
    {
        var operation = endpoint.Operation;
        var media = new MediaTypeResolver(endpoint.Api.Specification.Schemas);
        return new(Summarize(endpoint, generator, token), operation.Description,
            operation.Parameters.Select(parameter => new ParameterMetadata(parameter.Name, Name(parameter.Location),
                parameter.Required, parameter.Style, parameter.Explode, Schema(parameter.Schema), Media(parameter.Content),
                parameter.Description)).ToArray(),
            operation.RequestBody is { } body ? new(body.Required, Media(body.Content, media, request: true)) : null,
            operation.Responses.Select(response => new ResponseMetadata(response.StatusCode, response.Description,
                Media(response.Content, media))).ToArray(),
            AuthenticationResolver.Resolve(endpoint).Select(alternative => new AuthenticationAlternative(
                alternative.Requirements.Select(item => new AuthenticationRequirement(item.Scheme.Id,
                    item.Scheme.Type, item.Scheme.Scheme, item.Scheme.Name,
                    item.Scheme.Location is { } location ? Name(location) : null, item.Scopes,
                    item.Scheme.Kind, item.Scheme.BearerFormat)).ToArray(), alternative.Index, alternative.Anonymous,
                alternative.ProviderSupported, alternative.ProviderDiagnostics.Select(message =>
                    new RpcDiagnostic("unsupportedAuthentication", "error", message)).ToArray())).ToArray(),
            AuthenticationResolver.Strategies, Enum.GetValues<DownloadStrategy>(), Enum.GetValues<TransferStreamOwnership>());
    }

    public static RpcDiagnostic Diagnostic(OpenApiParseDiagnostic diagnostic) =>
        new(diagnostic.Code is { } code ? Name(code) : "openApi", Name(diagnostic.Severity),
            diagnostic.Message, diagnostic.Pointer);

    public static RpcDiagnostic Diagnostic(CodeGenerationDiagnostic diagnostic) =>
        new(Name(diagnostic.Code), "error", diagnostic.Message);

    public static string Name<T>(T value) where T : struct, Enum =>
        JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    private static MediaMetadata[] Media(IReadOnlyList<ApiMediaType> content, MediaTypeResolver? resolver = null, bool request = false) =>
        content.Select(media => new MediaMetadata(MediaTypeResolver.DisplayContentType(media.ContentType), Schema(media.Schema),
            resolver?.Describe(media, request))).ToArray();

    private static SchemaMetadata? Schema(ApiSchema? schema) =>
        schema is null ? null : new(schema.Reference, schema.Types.Select(Name).ToArray(), schema.Format,
            schema.ContentEncoding, schema.ContentMediaType);
}
