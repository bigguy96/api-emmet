using System.Text.Json;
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
        catch (Exception exception) when (exception is InvalidDataException or JsonException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            error.WriteLine($"Error — {exception.Message}");
            return 1;
        }
    }

    private async Task<int> ExecuteAsync(CliArguments arguments, CancellationToken cancellationToken)
    {
        if (arguments.Command == Command.Templates)
        {
            var action = arguments.Operands.FirstOrDefault();
            if (action == null && arguments.Options.Keys.Any(key => key != "--template-dir") ||
                action != null && arguments.Flag("--template-dir") ||
                action != "scaffold" && (arguments.Flag("--output-dir") || arguments.Flag("--profile")) ||
                action == "scaffold" && arguments.Flag("--pack-dir"))
                throw new CliUsageException("Use templates validate --pack-dir <directory> for a pack, or templates --template-dir <directory> to list loose files.");
        }
        if (arguments.Command == Command.Profiles || arguments.Command == Command.Templates && arguments.Operands.Count > 0)
            return await CatalogAsync(arguments, cancellationToken);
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

        var abbreviation = arguments.Operands.FirstOrDefault() ?? "";
        var methodText = DtoAbbreviation.MethodOnly(abbreviation, out var combinedAbbreviation);
        var schemaAbbreviation = arguments.Command == Command.Expand &&
            DtoAbbreviation.TryParseSchema(abbreviation, out _, out _);
        var combined = arguments.Flag("--with-dtos") || combinedAbbreviation;
        var request = !schemaAbbreviation && arguments.Command is (Command.Inspect or Command.Expand or Command.DtoDependencies)
            ? ParseRequest(arguments, methodText) : null;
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

        if (arguments.Command == Command.Security)
        {
            CliMetadata.WriteSecuritySchemes(output, specification);
            return 0;
        }

        if (arguments.Command == Command.SchemaList)
        {
            foreach (var schema in DtoSchemaCatalog.List(specification))
            {
                output.WriteLine($"{schema.Name}  {string.Join(", ", schema.Types)}  {schema.PropertyCount} properties");
            }

            return 0;
        }

        if (arguments.Command == Command.SchemaInspect)
        {
            var name = arguments.Operands[0];
            var key = DtoSchemaCatalog.Find(specification, name) ??
                throw new CliUsageException("Unknown schema. Use schema-list to find the exact name.");
            var schema = specification.Schemas[key];
            output.WriteLine($"{DtoSchemaCatalog.Name(key)}  {key}");
            output.WriteLine($"Types  {string.Join(", ", schema.Types)}");
            foreach (var (property, shape) in schema.Properties.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                output.WriteLine($"  {property}  {shape.Reference ?? string.Join(", ", shape.Types)}" +
                    (schema.RequiredProperties.Contains(property, StringComparer.Ordinal) ? "  required" : "  optional"));
            }

            return 0;
        }

        var dto = new CSharpDtoGenerator();
        var alias = apiName ?? AliasFromTitle(specification.Title);
        if (arguments.Command is Command.Dto or Command.DtoAll || schemaAbbreviation)
        {
            if (schemaAbbreviation && CliArguments.AuthenticationOptions.Concat(CliArguments.TransferOptions).Any(arguments.Flag))
            {
                throw new CliUsageException("Authentication, header, and transfer options apply to generated methods.");
            }

            var schemaName = abbreviation;
            if (schemaAbbreviation && DtoAbbreviation.TryParseSchema(abbreviation, out var requestedAlias, out schemaName) &&
                !alias.Equals(requestedAlias, StringComparison.OrdinalIgnoreCase))
            {
                throw new CliUsageException("The DTO abbreviation alias must match --api-name or the specification's default alias.");
            }

            var options = ReadDtoOptions(arguments);
            return await WriteDtoResultAsync(arguments.Command == Command.DtoAll
                ? await dto.GenerateAllAsync(specification, options, cancellationToken)
                : await dto.GenerateSchemaAsync(specification, schemaName, options, cancellationToken), arguments, cancellationToken);
        }

        var resolver = new EndpointResolver([new(alias, specification)]);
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

        if (arguments.Command == Command.DtoDependencies || combined)
        {
            var options = ReadDtoOptions(arguments);
            if (combined && arguments.Option("--template-dir") is not null)
            {
                throw new CliUsageException("Combined generation uses the bundled csharp-service template.");
            }

            var resultWithDtos = arguments.Command == Command.DtoDependencies
                ? await dto.GenerateEndpointAsync(match, ReadEnum(arguments, "--scope", DtoEndpointScope.All), options, cancellationToken)
                : await dto.GenerateMethodAsync(match, options, arguments.Option("--template") ?? request!.Template,
                    ReadGenerationOptions(arguments), cancellationToken);
            return await WriteDtoResultAsync(resultWithDtos, arguments, cancellationToken);
        }

        if (arguments.Options.Keys.Any(option => option is not ("--api-name" or "--spec" or "--template" or "--template-dir" or "--output" or "--overwrite" or "--output-dir" or
                "--profile" or "--pack" or "--pack-dir" or "--serializer" or "--template-options") &&
            !CliArguments.AuthenticationOptions.Contains(option) && !CliArguments.TransferOptions.Contains(option)))
        {
            throw new CliUsageException("Use --with-dtos to configure DTO output for an endpoint.");
        }

        var generator = new CSharpCodeGenerator(arguments.Option("--template-dir"));
        var result = await generator.GenerateAsync(match, arguments.Option("--template") ?? request!.Template,
            ReadGenerationOptions(arguments), cancellationToken);
        if (result.Code is not { } code)
        {
            foreach (var diagnostic in result.Diagnostics)
            {
                var template = diagnostic.Template is { } name ? $" ({name})" : "";
                error.WriteLine($"Error{template} — {diagnostic.Message}");
            }

            return 1;
        }

        if (arguments.Option("--output-dir") is not null)
        {
            GeneratedDtoFile[] files = result.SupportFile is { } support ? [new("ApiRequest.cs", code), support] :
                [new("ApiRequest.cs", code)];
            return await WriteDtoResultAsync(new(files, []), arguments, cancellationToken);
        }

        if (result.SupportFile is not null)
        {
            if (arguments.Option("--output") is not null)
            {
                throw new CliUsageException("Use --output-dir to save both the generated code and its transfer support file.");
            }

            error.WriteLine("This code uses ApiEmmetTransferSupport.cs. Use --output-dir to save both files.");
        }

        if (arguments.Option("--output") is { } path)
        {
            await WriteNewFileAsync(path, code, cancellationToken, arguments.Flag("--overwrite"));
            output.WriteLine($"Wrote {path}");
        }
        else
        {
            await output.WriteAsync(code.AsMemory(), cancellationToken);
        }

        return 0;
    }

    private GenerationRequest ParseRequest(CliArguments arguments, string text)
    {
        var abbreviation = arguments.Operands.Count == 2
            ? $"api:{arguments.Operands[0]}:{arguments.Operands[1]}"
            : text;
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

    private static async Task WriteNewFileAsync(string path, string code, CancellationToken cancellationToken, bool overwrite = false)
    {
        var target = Path.GetFullPath(path);
        CheckOutput(target, overwrite);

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
            File.Move(temporary, target, overwrite);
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

    private async Task<int> WriteDtoResultAsync(DtoResult result, CliArguments arguments, CancellationToken token)
    {
        foreach (var diagnostic in result.Diagnostics)
        {
            error.WriteLine($"{(diagnostic.IsError ? "Error" : "Info")} [{diagnostic.Code}] {diagnostic.Location} — {diagnostic.Message}");
        }

        var directory = arguments.Option("--output-dir");
        var outputFile = arguments.Option("--output");
        if (directory is not null && outputFile is not null || outputFile is not null && result.Files.Count > 1)
        {
            throw new CliUsageException("Use --output-dir for multiple files or --output for a single file.");
        }

        if (result.Files.Count == 0)
        {
            return result.Success ? 0 : 1;
        }

        if (directory is null && outputFile is null)
        {
            if (result.Files.Count != 1)
            {
                throw new CliUsageException("Use --output-dir for multiple files.");
            }

            await output.WriteAsync(result.Files[0].Code.AsMemory(), token);
            return result.Success ? 0 : 1;
        }

        var root = directory is null ? null : Path.GetFullPath(directory);
        var files = result.Files.Select(file => (Path: outputFile ?? Path.Combine(root!, file.FileName), file.Code)).ToArray();
        if (root is not null)
        {
            var info = Directory.CreateDirectory(root);
            if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException("Select a regular output directory.");
            }
        }

        var overwrite = arguments.Flag("--overwrite");
        foreach (var file in files)
        {
            CheckOutput(Path.GetFullPath(file.Path), overwrite);
        }

        foreach (var file in files)
        {
            await WriteNewFileAsync(file.Path, file.Code, token, overwrite);
            output.WriteLine($"Wrote {file.Path}");
        }

        return result.Success ? 0 : 1;
    }

    private static void CheckOutput(string path, bool overwrite)
    {
        if (Path.Exists(path) && (!overwrite || (File.GetAttributes(path) &
            (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0))
        {
            throw new IOException($"Output '{path}' already exists. Choose another path or use --overwrite for a regular file.");
        }
    }

    private static GenerationSelection Selection(CliArguments args) => new(
        args.Option("--profile"), args.Option("--pack"),
        args.Option("--pack-dir") is { } paths ? paths.Split(Path.PathSeparator).Select(Path.GetFullPath).ToArray() : null,
        args.Option("--serializer"), args.Option("--template-options") is { } json
            ? JsonSerializer.Deserialize<Dictionary<string, string>>(json) : null);

    private async Task<int> CatalogAsync(CliArguments args, CancellationToken token)
    {
        void Print(object value) => output.WriteLine(JsonSerializer.Serialize(value, new JsonSerializerOptions { WriteIndented = true }));
        var action = args.Operands.FirstOrDefault() ?? "list";
        var id = args.Operands.ElementAtOrDefault(1);
        if (args.Command == Command.Profiles)
        {
            if (action == "list" && id == null) Print(GenerationProfiles.All);
            else if (action == "inspect" && id != null) Print(GenerationProfiles.Resolve(new(id)));
            else throw new CliUsageException("Use profiles list or profiles inspect <id>.");
            return 0;
        }
        if (action == "scaffold" && id != null && args.Option("--output-dir") is { } directory)
        {
            var files = await TemplatePacks.ScaffoldAsync(id, args.Option("--profile"), token);
            if (Directory.Exists(directory) || File.Exists(directory))
                throw new CliUsageException("Choose a new output directory.");
            foreach (var (name, source) in files)
            {
                var path = Path.Combine(directory, name);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, true);
                await using var writer = new StreamWriter(stream);
                await writer.WriteAsync(source.AsMemory(), token);
            }
            output.WriteLine($"Created {id} in {directory}.");
            return 0;
        }
        var catalog = await TemplatePacks.DiscoverAsync(Selection(args).Directories, token);
        foreach (var message in catalog.Diagnostics) error.WriteLine(message);
        if (catalog.Diagnostics.Count != 0) return 1;
        if (action == "inspect" && id != null)
            Print(catalog.Packs.SingleOrDefault(p => p.Manifest.Id == id) ?? throw new CliUsageException("Unknown pack."));
        else if (action is "list" or "reload" or "validate" && id == null) Print(catalog.Packs);
        else throw new CliUsageException("Use templates --help for supported actions.");
        return 0;
    }

    private static DtoOptions ReadDtoOptions(CliArguments arguments) => new(
        arguments.Option("--namespace") ?? new DtoOptions().Namespace,
        ReadEnum(arguments, "--naming", DtoNaming.PascalCase), arguments.Option("--suffix") ?? "",
        ReadEnum(arguments, "--collection", DtoCollection.Array), !arguments.Flag("--no-xml"),
        !arguments.Flag("--no-attributes"), ReadEnum(arguments, "--layout", DtoLayout.SingleFile), Selection(arguments));

    private static CSharpGenerationOptions ReadGenerationOptions(CliArguments arguments)
    {
        int? alternative = null;
        if (arguments.Option("--auth-alternative") is { } text)
        {
            if (!int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var value))
            {
                throw new CliUsageException("--auth-alternative requires a zero-based index from inspect.");
            }

            alternative = value;
        }

        return new(ReadEnum(arguments, "--auth", CSharpAuthenticationMode.RequestCallback))
        {
            Selection = Selection(arguments),
            AuthenticationAlternative = alternative,
            CredentialProviderName = arguments.Option("--credential-provider") ?? "getCredential",
            IncludeOptionalHeaders = !arguments.Flag("--omit-optional-headers"),
            RequestMediaType = arguments.Option("--request-media"),
            ResponseMediaType = arguments.Option("--response-media"),
            StreamOwnership = ReadEnum(arguments, "--stream-ownership", TransferStreamOwnership.Preserve),
            DownloadStrategy = ReadEnum(arguments, "--download", DownloadStrategy.Destination),
            IncludeDownloadMetadata = arguments.Flag("--download-metadata"),
            FileInputName = arguments.Option("--file-input-name") ?? "UploadFile"
        };
    }

    private static T ReadEnum<T>(CliArguments arguments, string option, T fallback) where T : struct, Enum
    {
        var value = arguments.Option(option);
        return value is null ? fallback : Enum.GetNames<T>().Contains(value, StringComparer.OrdinalIgnoreCase)
            ? Enum.Parse<T>(value, ignoreCase: true)
            : throw new CliUsageException($"Use {option} with one of {string.Join(", ", Enum.GetNames<T>())}.");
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
