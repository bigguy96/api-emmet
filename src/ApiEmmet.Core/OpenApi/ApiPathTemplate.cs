using System.Text.RegularExpressions;

namespace ApiEmmet.Core.OpenApi;

internal static partial class ApiPathTemplate
{
    [GeneratedRegex("{([^{}]+)}", RegexOptions.CultureInvariant)]
    internal static partial Regex Placeholder();
}
