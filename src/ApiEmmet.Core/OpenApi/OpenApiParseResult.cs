namespace ApiEmmet.Core.OpenApi;

public enum OpenApiDiagnosticSeverity { Warning, Error }

public sealed record OpenApiParseDiagnostic(
    OpenApiDiagnosticSeverity Severity, string Message, string? Pointer = null);

/// <summary>Reports the source and diagnostics. A specification is returned only on success.</summary>
public sealed record OpenApiParseResult(
    string Source,
    OpenApiSpecification? Specification,
    IReadOnlyList<OpenApiParseDiagnostic> Diagnostics)
{
    public bool Success => Specification is not null;
}
