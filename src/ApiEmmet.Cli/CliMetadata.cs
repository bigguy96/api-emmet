using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.Generation;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.Cli;

internal static class CliMetadata
{
    public static void WriteList(TextWriter output, OpenApiSpecification specification)
    {
        output.WriteLine($"{specification.Title} {specification.Version} ({specification.Operations.Count} operations)");
        if (specification.Operations.Count == 0)
        {
            return;
        }

        var methodWidth = Math.Max(6, specification.Operations.Max(operation => operation.Method.Method.Length));
        var pathWidth = Math.Max(4, specification.Operations.Max(operation => operation.Path.Length));
        output.WriteLine($"{"METHOD".PadRight(methodWidth)}  {"PATH".PadRight(pathWidth)}  OPERATION ID");
        foreach (var operation in specification.Operations.OrderBy(operation => operation.Path, StringComparer.OrdinalIgnoreCase)
                     .ThenBy(operation => operation.Path, StringComparer.Ordinal)
                     .ThenBy(operation => operation.Method.Method, StringComparer.OrdinalIgnoreCase))
        {
            output.WriteLine($"{operation.Method.Method.PadRight(methodWidth)}  {operation.Path.PadRight(pathWidth)}  " +
                $"{operation.OperationId ?? "(no operation ID)"}");
        }
    }

    public static string DescribeOperation(ApiOperation operation) =>
        $"{operation.Method} {operation.Path} ({operation.OperationId ?? "no operation ID"})";

    public static void WriteOperation(TextWriter output, EndpointMatch match)
    {
        var operation = match.Operation;
        var mediaTypes = new MediaTypeResolver(match.Api.Specification.Schemas);
        output.WriteLine($"{DescribeOperation(operation)} — {match.Api.Specification.Title}");
        if (operation.Summary is { Length: > 0 } summary)
        {
            output.WriteLine(summary);
        }

        if (operation.Description is { Length: > 0 } description)
        {
            output.WriteLine(description);
        }

        if (operation.Tags.Count > 0)
        {
            output.WriteLine($"Tags  {string.Join(", ", operation.Tags)}");
        }

        if (operation.Parameters.Count > 0)
        {
            output.WriteLine("Parameters");
            foreach (var parameter in operation.Parameters)
            {
                var required = parameter.Required ? "required" : "optional";
                var schema = parameter.Content.Count == 0
                    ? DescribeSchema(parameter.Schema)
                    : DescribeContent(parameter.Content);
                output.WriteLine($"  {parameter.Location,-8} {parameter.Name} ({required})  {schema}");
                if (parameter.Description is { Length: > 0 } details)
                {
                    output.WriteLine($"    {details}");
                }
            }
        }

        if (operation.RequestBody is { } body)
        {
            output.WriteLine(body.Required ? "Request body (required)" : "Request body (optional)");
            if (body.Description is { Length: > 0 } details)
            {
                output.WriteLine($"  {details}");
            }

            output.WriteLine($"  {DescribeContent(body.Content)}");
            WriteMedia(body.Content, request: true);
        }

        output.WriteLine("Responses");
        foreach (var response in operation.Responses)
        {
            output.WriteLine($"  {response.StatusCode}  {response.Description}");
            output.WriteLine($"    {DescribeContent(response.Content)}");
            WriteMedia(response.Content, request: false);
        }

        output.WriteLine("Authentication");
        foreach (var alternative in AuthenticationResolver.Resolve(match))
        {
            var requirements = alternative.Requirements.Select(requirement =>
            {
                var scopes = requirement.Scopes.Count == 0 ? "" : $" [{string.Join(", ", requirement.Scopes)}]";
                return $"{requirement.Scheme.Id} ({requirement.Scheme.Kind}){scopes}";
            }).ToArray();
            output.WriteLine($"  Alternative {alternative.Index}  " +
                (alternative.Anonymous ? "Anonymous access allowed" : string.Join(" and ", requirements)));
            foreach (var diagnostic in alternative.ProviderDiagnostics)
            {
                output.WriteLine($"    {diagnostic}");
            }
        }

        if (operation.Security.Count == 0)
        {
            output.WriteLine("  None");
        }

        void WriteMedia(IReadOnlyList<ApiMediaType> content, bool request)
        {
            foreach (var item in content)
            {
                var media = mediaTypes.Describe(item, request);
                output.WriteLine($"    {media.Kind}  {media.ContentType}" + (media.Supported ? "" : $"  {media.Diagnostic}"));
                foreach (var part in media.Fields)
                {
                    output.WriteLine($"      {part.Name}  {part.Kind}" + (part.Multiple ? " array" : "") +
                        (part.Required ? " (required)" : " (optional)") +
                        (part.ContentType is { } value ? $"  {value}" : ""));
                }
            }
        }
    }

    public static void WriteSecuritySchemes(TextWriter output, OpenApiSpecification specification)
    {
        output.WriteLine($"Strategies  {string.Join(", ", AuthenticationResolver.Strategies)}");
        foreach (var scheme in AuthenticationResolver.Schemes(specification))
        {
            output.WriteLine($"{scheme.Id}  {scheme.Kind}" + (scheme.Name is null ? "" : $"  {scheme.Name}"));
            if (scheme.BearerFormat is { } format) { output.WriteLine($"  Bearer format  {format}"); }
            if (scheme.OpenIdConnectUrl is { } discovery) { output.WriteLine($"  Discovery  {discovery}"); }
            if (scheme.ProviderDiagnostic is { } problem) { output.WriteLine($"  {problem}"); }
            foreach (var flow in scheme.Flows)
            {
                output.WriteLine($"  {flow.Kind}  Scopes {string.Join(", ", flow.Scopes)}");
                if (flow.AuthorizationUrl is { } authorization) { output.WriteLine($"    Authorization  {authorization}"); }
                if (flow.TokenUrl is { } token) { output.WriteLine($"    Token endpoint  {token}"); }
            }
        }
    }

    private static string DescribeContent(IReadOnlyList<ApiMediaType> content) => content.Count == 0
        ? "No content"
        : string.Join(", ", content.Select(media => $"{MediaTypeResolver.DisplayContentType(media.ContentType)} ({DescribeSchema(media.Schema)})"));

    private static string DescribeSchema(ApiSchema? schema)
    {
        if (schema is null)
        {
            return "schema unspecified";
        }

        if (schema.Reference is { } reference)
        {
            return reference;
        }

        if (schema.Items is { } item)
        {
            return $"array of {DescribeSchema(item)}";
        }

        if (schema.Types.Count == 0)
        {
            return schema.EnumValuesJson.Count > 0 ? $"enum ({schema.EnumValuesJson.Count} values)" : "schema";
        }

        var types = string.Join(" | ", schema.Types.Select(type => type.ToString().ToLowerInvariant()));
        return schema.Format is { } format ? $"{types} ({format})" : types;
    }
}
