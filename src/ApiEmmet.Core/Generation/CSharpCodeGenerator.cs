using System.Text.RegularExpressions;
using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.Core.Generation;

public sealed partial class CSharpCodeGenerator
{
    public const string DefaultTemplateName = "csharp-service";

    private const string RequestTemplate = "csharp-request.sbn";
    internal static readonly string BundledDirectory = Path.Combine(AppContext.BaseDirectory, "Templates", "CSharp");
    private readonly string _templateDirectory;
    private readonly bool _loose;

    /// <summary>Loads named templates from the supplied directory or the bundled C# directory.</summary>
    public CSharpCodeGenerator(string? templateDirectory = null)
    {
        _loose = templateDirectory != null;
        _templateDirectory = templateDirectory is null ? BundledDirectory : Path.GetFullPath(templateDirectory);
    }

    /// <summary>Lists selectable template names in the configured directory.</summary>
    public IReadOnlyList<string> GetAvailableTemplates() =>
        Directory.EnumerateFiles(_templateDirectory, "*.sbn")
            .Where(path => Path.GetExtension(path) == ".sbn" &&
                !Path.GetFileName(path).Equals(RequestTemplate, StringComparison.OrdinalIgnoreCase) &&
                IsRegularTemplate(path))
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .Where(IsValidTemplateStem)
            .Order(StringComparer.Ordinal)
            .ToArray();

    /// <summary>Checks the operation's C# projection without loading or executing a template.</summary>
    public CodeGenerationDiagnostic? CheckSupport(EndpointMatch endpoint, CSharpGenerationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        try { GenerationProfiles.Resolve(options?.Selection); }
        catch (ArgumentException e) { return new(CodeGenerationErrorCode.UnsupportedOperation, e.Message); }
        return Project(endpoint, options, includeMethodName: false).Diagnostic;
    }

    /// <summary>Generates code for an already resolved operation. A null name selects csharp-service.</summary>
    /// <remarks>
    /// Supply DTOs corresponding to named object schemas and an HttpClient with a base address ending in '/'.
    /// Inline snippets use the method arguments as variables in scope and expose typed responses as result.
    /// </remarks>
    public Task<CodeGenerationResult> GenerateAsync(
        EndpointMatch endpoint,
        string? templateName = null,
        CSharpGenerationOptions? options = null,
        CancellationToken cancellationToken = default) =>
        GenerateAsync(endpoint, templateName, options, null, cancellationToken);

    internal async Task<CodeGenerationResult> GenerateAsync(
        EndpointMatch endpoint, string? templateName, CSharpGenerationOptions? options,
        CSharpTypeMapper? types, CancellationToken cancellationToken, PackRenderer? renderer = null)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        cancellationToken.ThrowIfCancellationRequested();
        templateName ??= DefaultTemplateName;
        var stem = templateName.EndsWith(".sbn", StringComparison.OrdinalIgnoreCase) ? templateName[..^4] : templateName;
        if (!IsValidTemplateStem(stem))
        {
            return Failure(CodeGenerationErrorCode.InvalidTemplateName,
                "Use a template name made of ASCII letters, digits, underscores, or hyphens, optionally ending in .sbn.");
        }

        var (model, diagnostic) = Project(endpoint, options, includeMethodName: true, types);
        if (model is null)
        {
            return new(null, [diagnostic!]);
        }

        try
        {
            renderer ??= await PackRenderer.CreateAsync(options?.Selection, stem == "csharp-inline" ? "inline" : "service",
                endpoint.Api.Specification, endpoint, null, cancellationToken);
            renderer.Require(stem == "csharp-inline" ? "inline" : "service", model);
        }
        catch (Exception e) when (PackRenderer.IsConfigurationError(e))
        {
            return Failure(CodeGenerationErrorCode.TemplateLoad, e.Message);
        }
        if (renderer.Legacy) model = LegacyProjection.Map(model, types);

        if (model.HeaderParameters.Count > 0 || model.Authentication.HasHeaderKey || model.Authentication.HasCookieKey)
        {
            var headers = await renderer.RenderAsync("Request/headers.sbn", model, cancellationToken).ConfigureAwait(false);
            if (!headers.Success)
            {
                return headers;
            }

            model = model with { HeaderCode = headers.Code };
        }

        if (model.Authentication.UsesCredentialProvider)
        {
            var provider = await renderer.RenderAsync("Request/credentials.sbn", model.Authentication, cancellationToken)
                .ConfigureAwait(false);
            if (!provider.Success)
            {
                return provider;
            }

            model = model with { ProviderCode = provider.Code };
        }

        if (model.TransferBody is not null)
        {
            var transfer = await renderer.RenderAsync("Transfer/request.sbn", model, cancellationToken).ConfigureAwait(false);
            if (!transfer.Success) { return transfer; }
            model = model with { TransferRequestCode = transfer.Code };
        }

        if (model.Response.IsTransfer || model.ValidateResponseMedia)
        {
            var transfer = await renderer.RenderAsync("Transfer/response.sbn", model, cancellationToken).ConfigureAwait(false);
            if (!transfer.Success) { return transfer; }
            model = model with { TransferResponseCode = transfer.Code };
        }

        var request = await renderer.RenderAsync(RequestTemplate, model, cancellationToken).ConfigureAwait(false);
        if (!request.Success)
        {
            return request;
        }

        var result = await renderer.RenderAsync($"{stem}.sbn", model with { RequestCode = request.Code },
            cancellationToken, _loose ? _templateDirectory : null).ConfigureAwait(false);
        result = result with
        {
            UsesProvider = model.Authentication.UsesCredentialProvider,
            UsesJsonOptions = model.UsesGeneratedDtos && (model.Body is not null ||
                model.Response is { IsTransfer: false, HasBody: true } ||
                model.TransferBody?.Fields.Any(part => part.Kind == "json") == true)
        };
        if (!result.Success || !model.UsesTransferSupport)
        {
            return result;
        }

        var support = await renderer.RenderAsync("Transfer/support.sbn", model, cancellationToken).ConfigureAwait(false);
        return support.Success ? result with
        {
            SupportDeclarations = support.Code,
            SupportFile = new("ApiEmmetTransferSupport.cs", renderer.Legacy ?
                $"namespace {model.TransferNamespace}\n{{\n{support.Code}\n}}\n" : $"#nullable enable\n\nnamespace {model.TransferNamespace};\n\n{support.Code}")
        } : support;
    }

    private static (CSharpTemplateContext? Model, CodeGenerationDiagnostic? Diagnostic) Project(
        EndpointMatch endpoint, CSharpGenerationOptions? options, bool includeMethodName, CSharpTypeMapper? types = null)
    {
        try
        {
            return (new CSharpProjection(endpoint.Api.Specification, types)
                .Create(endpoint.Operation, options ?? new(), includeMethodName), null);
        }
        catch (NotSupportedException exception)
        {
            return (null, new(CodeGenerationErrorCode.UnsupportedOperation, OpenApiDiagnosticRedactor.Redact(
                $"{endpoint.Operation.Method} {endpoint.Operation.Path}: {exception.Message}")));
        }
    }

    private static CodeGenerationResult Failure(CodeGenerationErrorCode code, string message, string? template = null) =>
        new(null, [new(code, message, template)]);

    private static bool IsValidTemplateStem(string stem) => TemplateStem().IsMatch(stem) && !DeviceName().IsMatch(stem);

    private static bool IsRegularTemplate(string path) =>
        (File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) == 0;

    [GeneratedRegex("\\A[A-Za-z0-9_-]+\\z", RegexOptions.CultureInvariant)]
    private static partial Regex TemplateStem();

    [GeneratedRegex("\\A(?:CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])\\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DeviceName();
}
