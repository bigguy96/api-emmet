using System.Reflection;
using System.Text.RegularExpressions;
using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.OpenApi;
using Scriban;
using Scriban.Runtime;
using Scriban.Syntax;

namespace ApiEmmet.Core.Generation;

public sealed partial class CSharpCodeGenerator
{
    public const string DefaultTemplateName = "csharp-service";

    private const string RequestTemplate = "csharp-request.sbn";
    internal static readonly string BundledDirectory = Path.Combine(AppContext.BaseDirectory, "Templates", "CSharp");
    private readonly string _templateDirectory;

    /// <summary>Loads named templates from the supplied directory or the bundled C# directory.</summary>
    public CSharpCodeGenerator(string? templateDirectory = null)
    {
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
        CSharpTypeMapper? types, CancellationToken cancellationToken)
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

        var fragments = Path.Combine(BundledDirectory, "Request");
        if (model.HeaderParameters.Count > 0 || model.Authentication.HasHeaderKey || model.Authentication.HasCookieKey)
        {
            var headers = await RenderAsync(fragments, "headers.sbn", model, cancellationToken).ConfigureAwait(false);
            if (!headers.Success)
            {
                return headers;
            }

            model = model with { HeaderCode = headers.Code };
        }

        if (model.Authentication.UsesCredentialProvider)
        {
            var provider = await RenderAsync(fragments, "credentials.sbn", model.Authentication, cancellationToken)
                .ConfigureAwait(false);
            if (!provider.Success)
            {
                return provider;
            }

            model = model with { ProviderCode = provider.Code };
        }

        var transferDirectory = Path.Combine(BundledDirectory, "Transfer");
        if (model.TransferBody is not null)
        {
            var transfer = await RenderAsync(transferDirectory, "request.sbn", model, cancellationToken).ConfigureAwait(false);
            if (!transfer.Success) { return transfer; }
            model = model with { TransferRequestCode = transfer.Code };
        }

        if (model.Response.IsTransfer || model.ValidateResponseMedia)
        {
            var transfer = await RenderAsync(transferDirectory, "response.sbn", model, cancellationToken).ConfigureAwait(false);
            if (!transfer.Success) { return transfer; }
            model = model with { TransferResponseCode = transfer.Code };
        }

        var request = await RenderAsync(BundledDirectory, RequestTemplate, model, cancellationToken).ConfigureAwait(false);
        if (!request.Success)
        {
            return request;
        }

        var result = await RenderAsync(_templateDirectory, $"{stem}.sbn", model with { RequestCode = request.Code },
            cancellationToken).ConfigureAwait(false);
        result = result with
        {
            UsesJsonOptions = model.UsesGeneratedDtos && (model.Body is not null ||
                model.Response is { IsTransfer: false, HasBody: true } ||
                model.TransferBody?.Fields.Any(part => part.Kind == "json") == true)
        };
        if (!result.Success || !model.UsesTransferSupport)
        {
            return result;
        }

        var support = await RenderAsync(transferDirectory, "support.sbn", model, cancellationToken).ConfigureAwait(false);
        return support.Success ? result with
        {
            SupportDeclarations = support.Code,
            SupportFile = new("ApiEmmetTransferSupport.cs", $"#nullable enable\n\nnamespace {model.TransferNamespace};\n\n{support.Code}")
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

    internal static async Task<CodeGenerationResult> RenderAsync(
        string directory, string fileName, object model, CancellationToken cancellationToken)
    {
        string source;
        try
        {
            var path = Path.Combine(directory, fileName);
            if (!IsRegularTemplate(path))
            {
                return Failure(CodeGenerationErrorCode.TemplateLoad, "The template must be a regular file.", fileName);
            }

            source = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failure(CodeGenerationErrorCode.TemplateLoad, exception.Message, fileName);
        }

        var template = Template.Parse(source, fileName);
        if (template.HasErrors)
        {
            return new(null, template.Messages.Select(message =>
                new CodeGenerationDiagnostic(CodeGenerationErrorCode.TemplateParse, message.ToString(), fileName)).ToArray());
        }

        var context = new TemplateContext
        {
            CancellationToken = cancellationToken,
            StrictVariables = true,
            EnableRelaxedMemberAccess = false,
            MemberFilter = member => member is PropertyInfo,
            NewLine = "\n"
        };
        // Deliberately leave TemplateLoader unset so a template cannot read other files via include.
        var globals = new ScriptObject { ["model"] = model };
        context.PushGlobal(globals);
        try
        {
            var code = await template.RenderAsync(context).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return string.IsNullOrWhiteSpace(code)
                ? Failure(CodeGenerationErrorCode.TemplateRender, "The template rendered no code.", fileName)
                : new(code.TrimEnd() + "\n", []);
        }
        catch (ScriptRuntimeException exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Failure(CodeGenerationErrorCode.TemplateRender, exception.Message, fileName);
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
