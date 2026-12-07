using ApiEmmet.Core.Abbreviations;
using ApiEmmet.Core.Generation;
using ApiEmmet.Core.OpenApi;

namespace ApiEmmet.Cli;

internal sealed class CliApplication(IOpenApiParser parser, TextWriter output, TextWriter error)
{
    private readonly AbbreviationParser _abbreviations = new();

    public async Task<int> RunAsync(string[] args, CancellationToken cancellationToken = default)
    {
        Command? command = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (args.Length == 0 || CliArguments.IsHelp(args[0]))
            {
                output.WriteLine(CliHelp.Text(null));
                return 0;
            }

            if (args[0] == "help")
            {
                if (args.Length == 1)
                {
                    output.WriteLine(CliHelp.Text(null));
                    return 0;
                }

                if (args.Length != 2)
                {
                    throw new CliUsageException("Supply one command to help.");
                }

                output.WriteLine(CliHelp.Text(GetCommand(args[1])));
                return 0;
            }

            command = GetCommand(args[0]);
            var arguments = args[1..];
            if (arguments.Any(CliArguments.IsHelp))
            {
                output.WriteLine(CliHelp.Text(command));
                return 0;
            }

            return await ExecuteAsync(CliArguments.Parse(command.Value, arguments), cancellationToken);
        }
        catch (CliUsageException exception)
        {
            error.WriteLine($"Error — {exception.Message}");
            var commandName = command is { } known ? $" {CliArguments.Name(known)}" : "";
            error.WriteLine($"Run 'api-emmet{commandName} --help' for usage.");
            return 2;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            error.WriteLine("Operation canceled.");
            return 130;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            error.WriteLine($"Error — {exception.Message}");
            return 1;
        }
    }

    private async Task<int> ExecuteAsync(CliArguments arguments, CancellationToken cancellationToken)
    {
        if (arguments.Command == Command.Templates)
        {
            var templates = new CSharpCodeGenerator(arguments.Option("--template-dir")).GetAvailableTemplates();
            foreach (var template in templates)
            {
                output.WriteLine(template);
            }

            if (templates.Count == 0)
            {
                output.WriteLine("No selectable .sbn templates found.");
            }

            return 0;
        }

        var request = arguments.Command is Command.Inspect or Command.Expand ? ParseRequest(arguments) : null;
        var apiName = arguments.Option("--api-name");
        if (apiName is not null && apiName.Any(character => !IsAliasCharacter(character)))
        {
            throw new CliUsageException("--api-name cannot contain whitespace, control characters, or colons.");
        }

        var parsed = await LoadAsync(arguments.Option("--spec")!, cancellationToken);
        foreach (var diagnostic in parsed.Diagnostics)
        {
            var location = diagnostic.Pointer is { Length: > 0 } pointer ? $" {pointer}" : "";
            error.WriteLine($"{diagnostic.Severity} — {parsed.Source}{location} — {diagnostic.Message}");
        }

        if (parsed.Specification is not { } specification)
        {
            return 1;
        }

        if (arguments.Command == Command.Validate)
        {
            output.WriteLine($"{specification.Title} {specification.Version} is valid ({specification.Operations.Count} operations).");
            return 0;
        }

        if (arguments.Command == Command.List)
        {
            CliMetadata.WriteList(output, specification);
            return 0;
        }

        var resolver = new EndpointResolver([new(apiName ?? AliasFromTitle(specification.Title), specification)]);
        var resolution = resolver.Resolve(request!);
        if (resolution.Match is not { } match)
        {
            WriteResolutionError(resolution, resolver, request!);
            return 1;
        }

        if (arguments.Command == Command.Inspect)
        {
            CliMetadata.WriteOperation(output, match);
            return 0;
        }

        var generator = new CSharpCodeGenerator(arguments.Option("--template-dir"));
        var result = await generator.GenerateAsync(match, arguments.Option("--template") ?? request!.Template,
            cancellationToken: cancellationToken);
        if (result.Code is not { } code)
        {
            foreach (var diagnostic in result.Diagnostics)
            {
                var template = diagnostic.Template is { } name ? $" ({name})" : "";
                error.WriteLine($"Error{template} — {diagnostic.Message}");
            }

            return 1;
        }

        if (arguments.Option("--output") is { } path)
        {
            await WriteNewFileAsync(path, code, cancellationToken);
            output.WriteLine($"Wrote {path}");
        }
        else
        {
            await output.WriteAsync(code.AsMemory(), cancellationToken);
        }

        return 0;
    }

    private GenerationRequest ParseRequest(CliArguments arguments)
    {
        var abbreviation = arguments.Operands.Count == 2
            ? $"api:{arguments.Operands[0]}:{arguments.Operands[1]}"
            : arguments.Operands[0];
        var parsed = _abbreviations.Parse(abbreviation);
        return parsed.Request ?? throw new CliUsageException(parsed.Error!.Message);
    }

    private Task<OpenApiParseResult> LoadAsync(string source, CancellationToken cancellationToken)
    {
        if (Uri.TryCreate(source, UriKind.Absolute, out var uri))
        {
            if (!uri.IsFile)
            {
                return parser.ParseUrlAsync(uri, cancellationToken);
            }

            if (source.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            {
                source = uri.LocalPath;
            }
        }

        return parser.ParseFileAsync(source, cancellationToken);
    }

    private void WriteResolutionError(EndpointResolutionResult resolution, EndpointResolver resolver, GenerationRequest request)
    {
        error.WriteLine($"Error — {resolution.Error!.Message}");
        foreach (var candidate in resolution.Candidates)
        {
            error.WriteLine($"  {candidate.Api.Name}  {CliMetadata.DescribeOperation(candidate.Operation)}");
        }

        if (resolution.Error.Code == EndpointResolutionErrorCode.ApiNotFound)
        {
            error.WriteLine("Use --api-name to set the alias for the selected specification.");
        }
        else if (resolution.Error.Code == EndpointResolutionErrorCode.EndpointNotFound)
        {
            var suggestions = resolver.Suggest(request.Endpoint.Value, request.Method, request.ApiName, limit: 5);
            foreach (var suggestion in suggestions)
            {
                error.WriteLine($"  Try {CliMetadata.DescribeOperation(suggestion.Endpoint.Operation)}");
            }

            if (suggestions.Count == 0)
            {
                error.WriteLine("Run list with the same --spec to see available endpoints.");
            }
        }
    }

    private static async Task WriteNewFileAsync(string path, string code, CancellationToken cancellationToken)
    {
        var target = Path.GetFullPath(path);
        if (File.Exists(target))
        {
            throw new IOException($"Output file '{path}' already exists. Choose another path.");
        }

        var temporary = Path.Combine(Path.GetDirectoryName(target)!, $".apiemmet-{Guid.NewGuid():N}.tmp");
        var created = false;
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                             bufferSize: 4096, FileOptions.Asynchronous))
            {
                created = true;
                await using var writer = new StreamWriter(stream);
                await writer.WriteAsync(code.AsMemory(), cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, target);
        }
        catch (IOException exception)
        {
            throw new IOException($"Could not write output file '{path}'. {exception.Message}", exception);
        }
        finally
        {
            if (created)
            {
                File.Delete(temporary);
            }
        }
    }

    private static bool IsAliasCharacter(char character) =>
        character != ':' && !char.IsWhiteSpace(character) && !char.IsControl(character);

    private static string AliasFromTitle(string title)
    {
        var alias = new string(title.Where(IsAliasCharacter).ToArray());
        return alias.Length == 0 ? "api" : alias;
    }

    private static Command GetCommand(string name) =>
        CliArguments.TryGetCommand(name, out var command) ? command
            : throw new CliUsageException($"Unknown command '{name}'.");
}
