namespace ApiEmmet.Cli;

internal enum Command { List, Inspect, Expand, Validate, Profiles, Templates, Security, SchemaList, SchemaInspect, Dto, DtoDependencies, DtoAll }

internal sealed record CliArguments(
    Command Command, IReadOnlyList<string> Operands, IReadOnlyDictionary<string, string> Options)
{
    public string? Option(string name) => Options.GetValueOrDefault(name);
    public bool Flag(string name) => Options.ContainsKey(name);
    public static IReadOnlyList<string> AuthenticationOptions { get; } =
        ["--auth", "--auth-alternative", "--credential-provider", "--omit-optional-headers"];
    public static IReadOnlyList<string> TransferOptions { get; } =
        ["--request-media", "--response-media", "--stream-ownership", "--download", "--download-metadata", "--file-input-name"];

    public static CliArguments Parse(Command command, IReadOnlyList<string> arguments)
    {
        string[] dtoOptions = ["--namespace", "--suffix", "--naming", "--collection", "--layout", "--output-dir",
            "--no-xml", "--no-attributes", "--overwrite"];
        var allowed = command switch
        {
            Command.List or Command.Validate or Command.Security or Command.SchemaList or Command.SchemaInspect => new[] { "--spec" },
            Command.Inspect => ["--spec", "--api-name"],
            Command.Expand => ["--spec", "--api-name", "--template", "--template-dir", "--output", "--with-dtos", .. dtoOptions,
                .. AuthenticationOptions, .. TransferOptions],
            Command.Dto or Command.DtoAll => ["--spec", "--output", .. dtoOptions],
            Command.DtoDependencies => ["--spec", "--api-name", "--scope", "--output", .. dtoOptions],
            Command.Profiles => [],
            Command.Templates => ["--template-dir", "--output-dir", "--pack-dir", "--profile"],
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };

        if (command is Command.Expand or Command.Dto or Command.DtoAll or Command.DtoDependencies)
            allowed = [.. allowed, "--profile", "--pack", "--pack-dir", "--serializer", "--template-options"];

        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        List<string> operands = [];
        for (var index = 0; index < arguments.Count; index++)
        {
            var argument = arguments[index];
            if (!argument.StartsWith('-'))
            {
                operands.Add(argument);
                continue;
            }

            var parts = argument.Split('=', 2);
            var option = parts[0] switch
            {
                "-s" => "--spec",
                "-t" => "--template",
                "-o" => "--output",
                _ => parts[0]
            };
            if (!allowed.Contains(option, StringComparer.Ordinal))
            {
                throw new CliUsageException($"Unknown option '{parts[0]}' for {Name(command)}.");
            }

            var flag = option is "--with-dtos" or "--overwrite" or "--no-xml" or "--no-attributes" or
                "--omit-optional-headers" or "--download-metadata";
            if (flag && parts.Length != 1)
            {
                throw new CliUsageException($"Option '{option}' takes no value.");
            }

            var value = flag ? "true" : parts.Length == 2 ? parts[1]
                : index + 1 < arguments.Count && !arguments[index + 1].StartsWith('-') ? arguments[++index] : null;
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new CliUsageException($"Option '{option}' requires a value.");
            }

            if (!options.TryAdd(option, value))
            {
                throw new CliUsageException($"Option '{option}' can only be supplied once.");
            }
        }

        if (command is not (Command.Templates or Command.Profiles) && !options.ContainsKey("--spec"))
        {
            throw new CliUsageException("Supply an OpenAPI file or URL with --spec.");
        }

        var validOperands = command switch
        {
            Command.Inspect or Command.DtoDependencies => operands.Count is 1 or 2,
            Command.Expand or Command.Dto or Command.SchemaInspect => operands.Count == 1,
            Command.Templates or Command.Profiles => operands.Count <= 2,
            _ => operands.Count == 0
        };
        if (!validOperands)
        {
            throw new CliUsageException(command switch
            {
                Command.Inspect or Command.DtoDependencies => "Supply one abbreviation or a method followed by an operation ID or route.",
                Command.Expand => "Supply one abbreviation, for example 'api:GET:GetLocation'.",
                Command.Dto or Command.SchemaInspect => "Supply a schema name. Use schema-list to find its exact name.",
                _ => $"{Name(command)} does not accept positional arguments."
            });
        }

        return new(command, operands, options);
    }

    public static bool IsHelp(string argument) => argument is "--help" or "-h";

    public static bool TryGetCommand(string name, out Command command)
    {
        // Check names explicitly so numeric enum values do not become commands.
        foreach (var candidate in Enum.GetValues<Command>())
        {
            if (name.Equals(Name(candidate), StringComparison.OrdinalIgnoreCase))
            {
                command = candidate;
                return true;
            }
        }

        command = default;
        return false;
    }

    public static string Name(Command command) => command switch
    {
        Command.SchemaList => "schema-list",
        Command.SchemaInspect => "schema-inspect",
        Command.DtoDependencies => "dto-dependencies",
        Command.DtoAll => "dto-all",
        _ => command.ToString().ToLowerInvariant()
    };
}

internal sealed class CliUsageException(string message) : Exception(message);
