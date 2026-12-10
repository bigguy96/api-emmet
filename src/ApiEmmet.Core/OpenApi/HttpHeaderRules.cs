namespace ApiEmmet.Core.OpenApi;

internal static class HttpHeaderRules
{
    private static readonly HashSet<string> Ignored = new(StringComparer.OrdinalIgnoreCase)
        { "Accept", "Content-Type", "Authorization" };
    private static readonly HashSet<string> Restricted = new(StringComparer.OrdinalIgnoreCase)
    {
        "Host", "Connection", "Keep-Alive", "Proxy-Connection", "Proxy-Authorization", "Proxy-Authenticate",
        "Transfer-Encoding", "Content-Length", "TE", "Trailer", "Upgrade", "Cookie", "Set-Cookie",
        "WWW-Authenticate", "Content-Encoding"
    };
    private static readonly HashSet<string> Content = new(StringComparer.OrdinalIgnoreCase)
    {
        "Content-Disposition", "Content-Language", "Content-Location", "Content-Range",
        "Content-MD5", "Expires", "Last-Modified"
    };

    public static bool IsIgnored(string name) => Ignored.Contains(name);
    public static bool IsRestricted(string name) => Restricted.Contains(name);
    public static bool IsContent(string name) => Content.Contains(name);
    public static bool IsToken(string name) => name.Length > 0 &&
        name.All(character => char.IsAsciiLetterOrDigit(character) ||
            "!#$%&'*+-.^_`|~".Contains(character));
}
