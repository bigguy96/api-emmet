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
        EndpointMatch endpoint, CSharpCodeGenerator generator, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var reason = generator.CheckSupport(endpoint);
        return new(Identity(endpoint), endpoint.Operation.Summary, endpoint.Operation.Tags,
            new(reason is null, reason is null ? [] : [Diagnostic(reason)]));
    }

    public static EndpointInspectResponse Inspect(
        EndpointMatch endpoint, CSharpCodeGenerator generator, CancellationToken token)
    {
        var operation = endpoint.Operation;
        var schemes = endpoint.Api.Specification.SecuritySchemes;
        return new(Summarize(endpoint, generator, token), operation.Description,
            operation.Parameters.Select(parameter => new ParameterMetadata(parameter.Name, Name(parameter.Location),
                parameter.Required, parameter.Style, parameter.Explode, Schema(parameter.Schema), Media(parameter.Content))).ToArray(),
            operation.RequestBody is { } body ? new(body.Required, Media(body.Content)) : null,
            operation.Responses.Select(response => new ResponseMetadata(response.StatusCode, response.Description,
                Media(response.Content))).ToArray(),
            operation.Security.Select(alternative => new AuthenticationAlternative(alternative.Requirements.Select(item =>
            {
                var scheme = schemes.GetValueOrDefault(item.SchemeId);
                return new AuthenticationRequirement(item.SchemeId, scheme?.Type, scheme?.Scheme, scheme?.Name,
                    scheme?.Location is { } location ? Name(location) : null, item.Scopes);
            }).ToArray())).ToArray());
    }

    public static RpcDiagnostic Diagnostic(OpenApiParseDiagnostic diagnostic) =>
        new(diagnostic.Code is { } code ? Name(code) : "openApi", Name(diagnostic.Severity),
            diagnostic.Message, diagnostic.Pointer);

    public static RpcDiagnostic Diagnostic(CodeGenerationDiagnostic diagnostic) =>
        new(Name(diagnostic.Code), "error", diagnostic.Message);

    public static string Name<T>(T value) where T : struct, Enum =>
        JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    private static MediaMetadata[] Media(IReadOnlyList<ApiMediaType> content) =>
        content.Select(media => new MediaMetadata(media.ContentType, Schema(media.Schema))).ToArray();

    private static SchemaMetadata? Schema(ApiSchema? schema) =>
        schema is null ? null : new(schema.Reference, schema.Types.Select(Name).ToArray(), schema.Format);
}
