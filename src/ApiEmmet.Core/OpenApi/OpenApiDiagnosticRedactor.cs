using System.Text.RegularExpressions;

namespace ApiEmmet.Core.OpenApi;

internal static partial class OpenApiDiagnosticRedactor
{
    private const string Mask = "[redacted]";

    public static OpenApiParseDiagnostic Redact(OpenApiParseDiagnostic diagnostic) => diagnostic with
    {
        Message = Redact(diagnostic.Message),
        Pointer = diagnostic.Pointer is { } pointer ? Redact(pointer) : null
    };

    public static string Redact(string text)
    {
        text = AbsoluteUri().Replace(text, match =>
        {
            var value = match.Value;
            var schemeDelimiter = value.IndexOf("://", StringComparison.Ordinal);
            var authorityStart = schemeDelimiter < 0 ? 2 : schemeDelimiter + 3;
            var authorityEnd = value.IndexOfAny(['/', '?', '#'], authorityStart);
            var authority = authorityEnd < 0 ? value[authorityStart..] : value[authorityStart..authorityEnd];
            var endOfCredentials = authority.LastIndexOf('@');
            if (endOfCredentials >= 0)
            {
                value = value[..authorityStart] + value[(authorityStart + endOfCredentials + 1)..];
            }

            var suffix = value.IndexOfAny(['?', '#']);
            if (suffix < 0)
            {
                return value;
            }

            var fragmentStart = value.IndexOf('#', suffix);
            var fragment = fragmentStart < 0 ? "" : value[fragmentStart..];
            var query = value[suffix] == '?' ? "?" + Mask : "";
            return value[..suffix] + query +
                (fragment.Length == 0 || JsonPointer().IsMatch(fragment) ? fragment : "#" + Mask);
        });
        text = RelativeQuery().Replace(text, "?" + Mask);
        return CredentialAssignment().Replace(text, "${key}" + Mask);
    }

    [GeneratedRegex("""(?:\b[a-z][a-z0-9+.-]*://|(?<![:/\w])//)[^\s"'<>]+""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AbsoluteUri();

    [GeneratedRegex(@"\A#/[A-Za-z0-9_~./%-]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex JsonPointer();

    [GeneratedRegex("""(?<=[^\s"'<>])\?[^\s"'<>?#][^\s"'<>]*""", RegexOptions.CultureInvariant)]
    private static partial Regex RelativeQuery();

    [GeneratedRegex("""(?<key>\b(?:authorization|(?:access|refresh|id|session)[_-]?token|token|api[_-]?key|client[_-]?secret|secret|pass(?:word|wd)?|signature|sig)\b["']?\s*[:=]\s*)(?:(?:bearer|basic)\s+)?(?:"[^"]*"|'[^']*'|[^\s"',;&<>]+)""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CredentialAssignment();
}
