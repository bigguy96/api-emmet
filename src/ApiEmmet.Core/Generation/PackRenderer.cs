using System.Text.Json;
using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.OpenApi;
using Scriban;
using Scriban.Runtime;
using Scriban.Syntax;

namespace ApiEmmet.Core.Generation;

internal sealed class PackRenderer(TemplatePack pack, GenerationProfile profile, ScriptObject globals)
{
    private static readonly JsonSerializerOptions Snake = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    private readonly long started = System.Diagnostics.Stopwatch.GetTimestamp();
    private int remaining = 16 * 1024 * 1024;
    public bool Legacy => profile.Id == GenerationProfiles.Legacy;
    public bool Supports(string mode) => pack.Manifest.Modes.Contains(mode);
    public static bool IsConfigurationError(Exception e) =>
        e is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException or JsonException;

    public static async Task<PackRenderer> CreateAsync(GenerationSelection? selection, string mode,
        OpenApiSpecification api, EndpointMatch? endpoint, DtoOptions? dto, CancellationToken token)
    {
        var pack = await TemplatePacks.SelectAsync(selection, mode, token);
        var profile = GenerationProfiles.Resolve(selection);
        var op = endpoint?.Operation;
        var data = new
        {
            ContextVersion = TemplatePacks.ContextVersion, Profile = profile,
            Options = selection?.Options ?? [], Namespace = dto?.Namespace, Naming = dto?.Naming.ToString(),
            Suffix = dto?.Suffix, Collection = dto?.Collection.ToString(),
            Api = new { Title = OpenApiDiagnosticRedactor.Redact(api.Title), api.Version },
            Endpoint = op == null ? null : new
            {
                op.OperationId, op.Path, Method = op.Method.Method,
                PathParameters = op.Parameters.Where(p => p.Location == ApiParameterLocation.Path).Select(p => p.Name),
                Request = op.RequestBody?.Content.Select(m => new { m.ContentType, Schema = m.Schema?.Reference }),
                Responses = op.Responses.Select(r => new { r.StatusCode,
                    Media = r.Content.Select(m => new { m.ContentType, Schema = m.Schema?.Reference }) })
            }
        };
        return new(pack, profile, (ScriptObject)ConvertData(JsonSerializer.SerializeToElement(data, Snake))!);
    }

    public void Require(string mode, CSharpTemplateContext model)
    {
        if (!Supports(mode)) throw new InvalidDataException($"Pack does not support {mode}.");
        void Check(string capability, bool needed)
        {
            if (needed && !pack.Manifest.Capabilities.Contains(capability))
                throw new InvalidDataException($"Select a pack supporting {capability}.");
        }
        Check("headers", model.HeaderParameters.Count != 0);
        Check("authentication", model.Authentication.Alternatives.Count != 0);
        Check("streaming", model.Response.Kind == "binary" || model.TransferBody?.UsesStreams == true);
        Check(model.Response.Kind, model.Response.HasBody || model.Response.IsTransfer);
        Check("json", model.Body != null || model.TransferBody?.Fields.Any(f => f.Kind == "json") == true);
        if (model.TransferBody != null) Check(model.TransferBody.Kind, true);
    }

    // No CLR model, service, delegate or loader crosses this boundary.
    private static object? ConvertData(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var obj = new ScriptObject();
                foreach (var field in element.EnumerateObject()) obj[field.Name] = ConvertData(field.Value);
                return obj;
            case JsonValueKind.Array:
                var array = new ScriptArray();
                foreach (var item in element.EnumerateArray()) array.Add(ConvertData(item));
                return array;
            case JsonValueKind.Number: return element.GetInt32();
            case JsonValueKind.String: return element.GetString();
            case JsonValueKind.Null: return null;
            default: return element.GetBoolean();
        }
    }

    public async Task<CodeGenerationResult> RenderAsync(string file, object model, CancellationToken token, string? loose = null)
    {
        token.ThrowIfCancellationRequested();
        var path = Path.Combine(loose ?? pack.Directory, file);
        var stage = CodeGenerationErrorCode.TemplateLoad;
        try
        {
            if (System.Diagnostics.Stopwatch.GetElapsedTime(started) > TimeSpan.FromSeconds(15))
                throw new InvalidDataException("Generation time limit exceeded.");
            Scriban.Template template;
            if (loose == null)
            {
                template = pack.Parsed.GetValueOrDefault(file) ?? throw new FileNotFoundException($"Missing template {file}.");
            }
            else
            {
                var source = await TemplatePacks.ReadFileAsync(TemplatePacks.CheckDirectory(loose), file, token);
                stage = CodeGenerationErrorCode.TemplateRender;
                template = TemplatePacks.Parse(source, path);
            }
            stage = CodeGenerationErrorCode.TemplateRender;
            if (template.HasErrors)
                return new(null, template.Messages.Select(m => new CodeGenerationDiagnostic(
                    CodeGenerationErrorCode.TemplateParse, m.ToString(), file)).ToArray());
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            var context = new TemplateContext(new ScriptObject())
            {
                CancellationToken = timeout.Token, StrictVariables = true, EnableRelaxedMemberAccess = false,
                MemberFilter = _ => false, NewLine = "\n", RecursiveLimit = 32, LoopLimit = 4096,
                OutputLimit = 2097152, LimitToString = 2097152,
                OnOutputLimit = ScriptLimitBehavior.Throw, OnStringLimit = ScriptLimitBehavior.Throw
            };
            context.PushGlobal(globals.Clone(false));
            context.PushGlobal(new ScriptObject { ["model"] = ConvertData(JsonSerializer.SerializeToElement(model, Snake)) });
            var code = await template.RenderAsync(context);
            timeout.Token.ThrowIfCancellationRequested();
            if ((remaining -= code.Length) < 0) throw new InvalidDataException("Generation output limit exceeded.");
            if (string.IsNullOrWhiteSpace(code)) throw new InvalidDataException("The template rendered no code.");
            return new(code.TrimEnd() + "\n", []);
        }
        catch (Exception e) when (IsConfigurationError(e) || e is ScriptRuntimeException or OperationCanceledException or InvalidOperationException)
        {
            token.ThrowIfCancellationRequested();
            return new(null, [new(stage, OpenApiDiagnosticRedactor.Redact($"{path}: {e.Message}"), file)]);
        }
    }
}
