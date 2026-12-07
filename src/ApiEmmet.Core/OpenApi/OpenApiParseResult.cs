namespace ApiEmmet.Core.OpenApi;

public enum OpenApiDiagnosticSeverity { Warning, Error }

public enum OpenApiDiagnosticCode { MissingPathParameter, ExtraPathParameter, NonrequiredPathParameter }

public sealed record OpenApiParseDiagnostic(
    OpenApiDiagnosticSeverity Severity, string Message, string? Pointer = null)
{
    public OpenApiDiagnosticCode? Code { get; init; }
}

/// <summary>Reports the source and diagnostics. A specification is returned only on success.</summary>
public sealed record OpenApiParseResult(
    string Source,
    OpenApiSpecification? Specification,
    IReadOnlyList<OpenApiParseDiagnostic> Diagnostics)
{
    public bool Success => Specification is not null;
}
