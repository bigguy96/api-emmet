using ApiEmmet.Core.Abbreviations;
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
        }

        output.WriteLine("Responses");
        foreach (var response in operation.Responses)
        {
            output.WriteLine($"  {response.StatusCode}  {response.Description}");
            output.WriteLine($"    {DescribeContent(response.Content)}");
        }

        output.WriteLine("Authentication");
        foreach (var alternative in operation.Security)
        {
            var requirements = alternative.Requirements.Select(requirement =>
            {
                var metadata = match.Api.Specification.SecuritySchemes.GetValueOrDefault(requirement.SchemeId);
                var kind = metadata?.Scheme ?? metadata?.Type;
                var type = kind is null ? "" : $" ({kind})";
                var scopes = requirement.Scopes.Count == 0 ? "" : $" [{string.Join(", ", requirement.Scopes)}]";
                return $"{requirement.SchemeId}{type}{scopes}";
            }).ToArray();
            output.WriteLine(requirements.Length == 0 ? "  Anonymous access allowed" : $"  {string.Join(" and ", requirements)}");
        }

        if (operation.Security.Count == 0)
        {
            output.WriteLine("  None");
        }
    }

    private static string DescribeContent(IReadOnlyList<ApiMediaType> content) => content.Count == 0
        ? "No content"
        : string.Join(", ", content.Select(media => $"{media.ContentType} ({DescribeSchema(media.Schema)})"));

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
            return schema.EnumValuesJson.Count > 0 ? $"enum {string.Join(", ", schema.EnumValuesJson)}" : "schema";
        }

        var types = string.Join(" | ", schema.Types.Select(type => type.ToString().ToLowerInvariant()));
        return schema.Format is { } format ? $"{types} ({format})" : types;
    }
}
