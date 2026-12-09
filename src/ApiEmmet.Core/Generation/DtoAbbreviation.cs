namespace ApiEmmet.Core.Generation;

public static class DtoAbbreviation
{
    // Five fields keep the DTO verb in the slot reserved for an HTTP method.
    public static bool TryParseSchema(string text, out string alias, out string schema)
    {
        var parts = text.Split(':');
        if (parts is [var prefix, var api, var verb, var name, var mode] &&
            prefix.Equals("api", StringComparison.OrdinalIgnoreCase) &&
            verb.Equals("dto", StringComparison.OrdinalIgnoreCase) &&
            mode.Equals("model", StringComparison.OrdinalIgnoreCase) &&
            name.Length > 0)
        {
            alias = api;
            schema = Uri.UnescapeDataString(name);
            return true;
        }

        alias = schema = "";
        return false;
    }

    // A sixth field leaves all existing five-field custom template abbreviations usable.
    public static string MethodOnly(string text, out bool includeDtos)
    {
        const string suffix = ":with-dtos";
        includeDtos = text.Count(character => character == ':') == 5 &&
            text.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);
        return includeDtos ? text[..^suffix.Length] : text;
    }
}
