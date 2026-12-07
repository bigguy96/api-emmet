namespace ApiEmmet.Cli;

internal enum Command { List, Inspect, Expand, Validate, Templates }

internal sealed record CliArguments(
    Command Command, IReadOnlyList<string> Operands, IReadOnlyDictionary<string, string> Options)
{
    public string? Option(string name) => Options.GetValueOrDefault(name);

    public static CliArguments Parse(Command command, IReadOnlyList<string> arguments)
    {
        var allowed = command switch
        {
            Command.List or Command.Validate => new[] { "--spec" },
            Command.Inspect => ["--spec", "--api-name"],
            Command.Expand => ["--spec", "--api-name", "--template", "--template-dir", "--output"],
            Command.Templates => ["--template-dir"],
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };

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

            var value = parts.Length == 2 ? parts[1]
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

        if (command != Command.Templates && !options.ContainsKey("--spec"))
        {
            throw new CliUsageException("Supply an OpenAPI file or URL with --spec.");
        }

        var validOperands = command switch
        {
            Command.Inspect => operands.Count is 1 or 2,
            Command.Expand => operands.Count == 1,
            _ => operands.Count == 0
        };
        if (!validOperands)
        {
            throw new CliUsageException(command switch
            {
                Command.Inspect => "Supply one abbreviation or a method followed by an operation ID or route.",
                Command.Expand => "Supply one abbreviation, for example 'api:GET:GetLocation'.",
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

    public static string Name(Command command) => command.ToString().ToLowerInvariant();
}

internal sealed class CliUsageException(string message) : Exception(message);
