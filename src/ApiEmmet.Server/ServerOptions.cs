using System.Globalization;

namespace ApiEmmet.Server;

internal sealed record ServerOptions(
    bool AllowRemote = false,
    int MaxSpecificationBytes = 16 * 1024 * 1024,
    int MaxMessageBytes = 1024 * 1024,
    int HttpTimeoutSeconds = 15,
    int MaxApis = 32)
{
    public const string Help = """
        Usage  dotnet run --project src/ApiEmmet.Server -- [options]

        Runs API Emmet's JSON-RPC server over standard input and output.

          --allow-remote             Allow unauthenticated HTTPS specification URLs.
          --max-spec-bytes <n>       Maximum bytes per specification (default 16777216).
          --max-message-bytes <n>    Maximum bytes per incoming RPC body (default 1048576).
          --http-timeout-seconds <n> Timeout for an entire HTTPS download (default 15).
          --max-apis <n>             Maximum cached API aliases (default 32).
          -h, --help                 Show this help on stderr.
        """;

    public static ServerOptions Parse(string[] arguments)
    {
        var options = new ServerOptions();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < arguments.Length; index++)
        {
            var argument = arguments[index];
            if (!seen.Add(argument))
            {
                throw new ArgumentException("Each server option can be supplied once.");
            }

            options = argument switch
            {
                "--allow-remote" => options with { AllowRemote = true },
                "--max-spec-bytes" => options with { MaxSpecificationBytes = Number(256 * 1024 * 1024) },
                "--max-message-bytes" => options with { MaxMessageBytes = Number(16 * 1024 * 1024) },
                "--http-timeout-seconds" => options with { HttpTimeoutSeconds = Number(300) },
                "--max-apis" => options with { MaxApis = Number(256) },
                _ => throw new ArgumentException("Unknown server startup option. Run with --help for usage.")
            };

            int Number(int maximum)
            {
                if (++index < arguments.Length &&
                    int.TryParse(arguments[index], NumberStyles.None, CultureInfo.InvariantCulture, out var value) &&
                    value > 0 && value <= maximum)
                {
                    return value;
                }

                throw new ArgumentException($"{argument} requires an integer from 1 to {maximum}.");
            }
        }

        return options;
    }
}
