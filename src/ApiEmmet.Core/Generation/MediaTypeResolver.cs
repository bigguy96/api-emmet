using System.Net.Http.Headers;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.Core.Generation;

public enum ApiMediaKind { Unsupported, Json, Text, Binary, Multipart, Form }
public sealed record TransferField(string Name, string Kind, bool Required, bool Multiple, bool Explode,
    string? ContentType, ApiSchema Schema);
public sealed record MediaCapability(string ContentType, ApiMediaKind Kind, bool Supported, string? Diagnostic,
    IReadOnlyList<TransferFieldDescription> Fields);
public sealed record TransferFieldDescription(string Name, string Kind, bool Required, bool Multiple, bool Explode, string? ContentType);

internal sealed record SelectedMedia(ApiMediaType Media, ApiMediaKind Kind);
internal sealed record SelectedResponse(ApiResponse Response, IReadOnlyList<SelectedMedia> Content);

public sealed class MediaTypeResolver(IReadOnlyDictionary<string, ApiSchema> schemas)
{
    internal static IReadOnlyList<string> BinaryMediaTypes { get; } = [
        "application/octet-stream", "application/pdf", "application/zip", "image/png", "image/jpeg",
        "image/gif", "image/webp", "image/tiff", "image/bmp"
    ];
    public MediaCapability Describe(ApiMediaType media, bool request)
    {
        var kind = ApiMediaKind.Unsupported;
        try
        {
            kind = Classify(media, request, schemas);
            var fields = kind is ApiMediaKind.Form or ApiMediaKind.Multipart
                ? Fields(media, kind).Select(field => new TransferFieldDescription(field.Name, field.Kind, field.Required,
                    field.Multiple, field.Explode, field.ContentType)).ToArray() : [];
            return new(media.ContentType, kind, true, null, fields);
        }
        catch (NotSupportedException exception)
        {
            return new(DisplayContentType(media.ContentType), kind, false,
                OpenApiDiagnosticRedactor.Redact(exception.Message), []);
        }
    }

    public static string DisplayContentType(string value) =>
        OpenApiDiagnosticRedactor.Redact(value.Any(char.IsControl)
            ? string.Concat(value.Select(character => char.IsControl(character) ? ' ' : character))
            : value);

    internal SelectedMedia? Request(ApiRequestBody? request, string? selection)
    {
        if (request is not null)
        {
            return Select(request.Content, selection, request: true).Single();
        }

        return selection is null ? null : throw new NotSupportedException("This operation declares no request body.");
    }

    internal SelectedResponse[] Responses(IReadOnlyList<ApiResponse> responses, string? selection)
    {
        var success = responses.Where(response => IsSuccess(response.StatusCode)).ToArray();
        if (success.Length == 0)
        {
            throw new NotSupportedException("No successful (2xx) response is declared.");
        }

        var result = success.Select(response => new SelectedResponse(response,
            response.StatusCode is "204" or "205" || response.Content.Count == 0
                ? [] : Select(response.Content, selection, request: false))).ToArray();
        var kinds = result.SelectMany(response => response.Content).Select(content => content.Kind).Distinct().ToArray();
        if (kinds.Length > 1 || (kinds.Length == 0 && selection is not null))
        {
            throw new NotSupportedException("The successful responses do not have a common supported representation. Select a media type offered by each response with a body.");
        }

        return result;
    }

    public static bool IsSuccess(string status) => status.Equals("2XX", StringComparison.OrdinalIgnoreCase) ||
        status.Length == 3 && status[0] == '2' && char.IsAsciiDigit(status[1]) && char.IsAsciiDigit(status[2]);

    internal static ApiMediaKind Kind(string contentType)
    {
        var media = Parse(contentType).MediaType!.ToLowerInvariant();
        return media switch
        {
            "application/json" or "text/json" => ApiMediaKind.Json,
            _ when media.EndsWith("+json", StringComparison.Ordinal) => ApiMediaKind.Json,
            "text/plain" => ApiMediaKind.Text,
            _ when BinaryMediaTypes.Contains(media, StringComparer.Ordinal) => ApiMediaKind.Binary,
            "multipart/form-data" => ApiMediaKind.Multipart,
            "application/x-www-form-urlencoded" => ApiMediaKind.Form,
            _ => ApiMediaKind.Unsupported
        };
    }

    internal static MediaTypeHeaderValue Parse(string contentType)
    {
        if (contentType.Any(character => character is < ' ' or > '~') || contentType != DisplayContentType(contentType) ||
            !MediaTypeHeaderValue.TryParse(contentType, out var value) || value.MediaType is not { } name || name.Contains('*'))
        {
            throw new NotSupportedException("Use a concrete media type without wildcards, credentials, or control characters.");
        }

        return value;
    }

    private SelectedMedia[] Select(IReadOnlyList<ApiMediaType> content, string? selection, bool request)
    {
        IEnumerable<ApiMediaType> candidates = content;
        if (selection is not null)
        {
            var target = Parse(selection);
            candidates = content.Where(item =>
                MediaTypeHeaderValue.TryParse(item.ContentType, out var declared) &&
                (target.Parameters.Count == 0
                    ? string.Equals(target.MediaType, declared.MediaType, StringComparison.OrdinalIgnoreCase)
                    : target.Equals(declared)));
        }

        var supported = candidates.Select(item => (Media: item, Capability: Describe(item, request))).ToArray();
        var available = supported.Where(entry => entry.Capability.Supported)
            .Select(entry => new SelectedMedia(entry.Media, entry.Capability.Kind)).ToArray();
        if (available.Length == 0)
        {
            throw new NotSupportedException(supported.FirstOrDefault().Capability?.Diagnostic ??
                $"The selected {(request ? "request" : "response")} media type is not declared. Inspect the operation for available media types.");
        }

        var kinds = available.Select(entry => entry.Kind).Distinct().ToArray();
        if (kinds.Length > 1 || (available.Length > 1 && (selection is not null || request && kinds[0] != ApiMediaKind.Json)))
        {
            throw new NotSupportedException($"Select an unambiguous {(request ? "request" : "response")} media type from endpoint inspection.");
        }

        return kinds[0] == ApiMediaKind.Json && selection is null
            ? [available.OrderBy(entry => Parse(entry.Media.ContentType).MediaType!.ToLowerInvariant() switch
                { "application/json" => 0, "text/json" => 2, _ => 1 }).First()]
            : available;
    }

    internal TransferField[] Fields(ApiMediaType media, ApiMediaKind kind)
    {
        var schema = Resolve(media.Schema, schemas);
        if (schema is null || CSharpTypeMapper.GetShapeType(schema) != ApiSchemaType.Object ||
            schema.Properties.Count == 0 || !schema.RequiredProperties.All(schema.Properties.ContainsKey) ||
            schema.AdditionalProperties is not null || media.Encoding.Keys.Any(key => !schema.Properties.ContainsKey(key)))
        {
            throw new NotSupportedException("Declare form fields and their encoding on a concrete object schema.");
        }

        return schema.Properties.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair =>
        {
            var (name, property) = pair;
            if (name.Length == 0 || name.Any(character => character is < ' ' or > '~' or '"' or '\\'))
            {
                throw new NotSupportedException("A form field has an unsafe wire name.");
            }

            var encoding = media.Encoding.GetValueOrDefault(name);
            if (encoding?.UnsupportedOptions == true || encoding?.Style is { } style &&
                !style.Equals("form", StringComparison.OrdinalIgnoreCase))
            {
                throw new NotSupportedException($"Field '{name}' requires form style without custom part headers or nested encoding.");
            }

            var field = Resolve(property, schemas)!;
            var multiple = CSharpTypeMapper.GetShapeType(field) == ApiSchemaType.Array;
            var item = multiple ? Resolve(field.Items, schemas) ??
                throw new NotSupportedException($"Array field '{name}' must declare item types.") : field;
            var partMedia = encoding?.ContentType ?? item.ContentMediaType;
            var isFile = IsRawBinary(item, partMedia, allowEmpty: true);
            var shape = CSharpTypeMapper.GetShapeType(item);
            var json = !isFile && (shape is ApiSchemaType.Object or ApiSchemaType.Array ||
                partMedia is not null && Kind(partMedia) == ApiMediaKind.Json);
            var explode = kind == ApiMediaKind.Multipart && encoding?.Style is null || encoding?.Explode != false;
            if (isFile || json)
            {
                if (kind != ApiMediaKind.Multipart || multiple && (json || !explode) ||
                    partMedia is not null && Kind(partMedia) != (isFile ? ApiMediaKind.Binary : ApiMediaKind.Json))
                {
                    throw new NotSupportedException($"Field '{name}' needs repeated file parts or one structured JSON part in multipart/form-data.");
                }
            }
            else if (shape is not (ApiSchemaType.String or ApiSchemaType.Number or ApiSchemaType.Integer or ApiSchemaType.Boolean) ||
                partMedia is not null && (kind != ApiMediaKind.Multipart || Kind(partMedia) != ApiMediaKind.Text))
            {
                throw new NotSupportedException($"Field '{name}' needs a scalar or scalar array with compatible text encoding.");
            }

            return new TransferField(name, isFile ? "file" : json ? "json" : "primitive", schema.RequiredProperties.Contains(name),
                multiple, explode, partMedia ?? (isFile ? "application/octet-stream" : json ? "application/json" : null), property);
        }).ToArray();
    }

    private static ApiMediaKind Classify(ApiMediaType media, bool request, IReadOnlyDictionary<string, ApiSchema> schemas)
    {
        var header = Parse(media.ContentType);
        var kind = Kind(media.ContentType);
        if (kind == ApiMediaKind.Unsupported || !request && kind is ApiMediaKind.Form or ApiMediaKind.Multipart)
        {
            throw new NotSupportedException($"Media type '{header.MediaType}' is unsupported for this {(request ? "request" : "response")}.");
        }

        if (kind == ApiMediaKind.Multipart && header.Parameters.Count != 0)
        {
            throw new NotSupportedException("Declare multipart/form-data without parameters. The generated client supplies the boundary.");
        }
        if (request && kind == ApiMediaKind.Text && header.CharSet is { } charset &&
            !charset.Trim('"').Equals("utf-8", StringComparison.OrdinalIgnoreCase))
        {
            throw new NotSupportedException("The text request template uses UTF-8.");
        }

        if (kind is ApiMediaKind.Json && !HasRawJsonFormat(media.Schema, schemas))
        {
            return kind;
        }

        var schema = Resolve(media.Schema, schemas);
        if (kind == ApiMediaKind.Binary && !IsRawBinary(schema, media.ContentType, allowEmpty: true) ||
            kind == ApiMediaKind.Text && (schema is not null && CSharpTypeMapper.GetShapeType(schema) is not (null or ApiSchemaType.String) ||
                schema?.Format is "binary" or "byte" || schema?.ContentEncoding is not null) ||
            kind == ApiMediaKind.Json)
        {
            throw new NotSupportedException($"The schema is incompatible with the '{header.MediaType}' wire representation.");
        }

        return kind;
    }

    private static bool HasRawJsonFormat(ApiSchema? schema, IReadOnlyDictionary<string, ApiSchema> schemas)
    {
        var limit = 64;
        while (schema?.Reference is { } key && limit-- > 0 && schemas.TryGetValue(key, out var target))
        {
            schema = target;
        }
        return schema is { Format: "binary", ContentEncoding: null };
    }

    private static bool IsRawBinary(ApiSchema? schema, string? mediaType, bool allowEmpty)
    {
        var shape = schema is null ? null : CSharpTypeMapper.GetShapeType(schema);
        return schema?.ContentEncoding is null && schema?.Format != "byte" &&
            (schema?.Format == "binary" && shape is null or ApiSchemaType.String ||
             shape is null && allowEmpty && schema?.Format is null ||
             shape == ApiSchemaType.String && schema?.Format is null && mediaType is not null && Kind(mediaType) == ApiMediaKind.Binary);
    }

    internal static ApiSchema? Resolve(ApiSchema? schema, IReadOnlyDictionary<string, ApiSchema> schemas)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (schema?.Reference is { } reference)
        {
            if (schema.ReferenceSiblings.Keys.Any(key => key is not ("description" or "title" or "$comment")) ||
                !seen.Add(reference) || seen.Count > 64 || !schemas.TryGetValue(reference, out schema))
            {
                throw new NotSupportedException("Resolve the transfer schema to a concrete type without constrained or cyclic aliases.");
            }
        }

        if (schema is not null && (schema.AllOf.Count != 0 || schema.OneOf.Count != 0 || schema.AnyOf.Count != 0 ||
            schema.HasDiscriminator || schema.Types.Count(type => type != ApiSchemaType.Null) > 1))
        {
            throw new NotSupportedException("Use a concrete transfer schema without composition or unions.");
        }

        return schema;
    }
}
