namespace ApiEmmet.Cli;

internal static class CliHelp
{
    public static string Text(Command? command) => command switch
    {
        Command.List => """
            Usage  api-emmet list --spec <path-or-url>

            List HTTP methods, OpenAPI paths, and operation IDs.
            """,
        Command.Inspect => """
            Usage  api-emmet inspect --spec <path-or-url> <method> <operation-id-or-route>
                   api-emmet inspect --spec <path-or-url> <abbreviation>

            Show parameters, request bodies, responses, and authentication metadata.
            Use --api-name <alias> to override the alias derived from the document title.
            """,
        Command.Expand => """
            Usage  api-emmet expand --spec <path-or-url> <abbreviation> [options]

            --profile <id> --pack <id> --pack-dir <directory> --serializer <name> --template-options <json>

            Abbreviations
              api:method:operationId
              api:method:operationId:template
              api:apiName:method:operationId:template
              api:apiName:dto:schema:model
              api:apiName:method:operationId:csharp-service:with-dtos

            An exact OpenAPI route can replace the operation ID.

            Options
              --template, -t <name>  Override the abbreviation's template. Defaults to csharp-service.
              --template-dir <dir>   Read the selected .sbn file from this directory.
              --api-name <alias>     Override the alias derived from the document title.
              --output, -o <file>    Write a new file. With no option, code goes to stdout.
              --with-dtos            Generate the service method and its DTO dependencies.
              --overwrite            Allow replacing an existing output file.
              --auth <strategy>      RequestCallback (default), HttpClientHandler, or CredentialProvider.
              --auth-alternative <n> Zero-based index from inspect for CredentialProvider.
              --credential-provider <name>  Name the generated provider parameter.
              --omit-optional-headers       Generate only required header parameters.
              --request-media <type>       Select a request media type shown by inspect.
              --response-media <type>      Select a successful response media type.
              --stream-ownership <mode>    Preserve (default) or Transfer upload streams.
              --download <mode>            Destination (default) or Owned for binary responses.
              --download-metadata          Include media type, length, and filename metadata.
              --file-input-name <name>     Name the generated multipart file input type.
              --output-dir <dir>           Save code and any required companion support file.

            See dto --help for DTO generation options.
            """,
        Command.Validate => """
            Usage  api-emmet validate --spec <path-or-url>

            Load and validate an OpenAPI JSON or YAML document. Print diagnostics to stderr.
            """,
        Command.Profiles => "Usage  api-emmet profiles list | inspect <id>",
        Command.Templates => """
            Usage  api-emmet templates [--template-dir <dir>]

                   api-emmet templates list|reload|validate [--pack-dir <directory>]
                   api-emmet templates inspect <id> [--pack-dir <directory>]
                   api-emmet templates scaffold <id> --output-dir <new-directory> [--profile <id>]

            List bundled templates or selectable .sbn files in the specified directory.
            """,
        Command.Security => """
            Usage  api-emmet security --spec <path-or-url>

            List declared schemes, supported strategies, OAuth flows and scopes.
            Use inspect to see effective security alternatives for an operation.
            """,
        Command.SchemaList => "Usage  api-emmet schema-list --spec <path-or-url>",
        Command.SchemaInspect => "Usage  api-emmet schema-inspect --spec <path-or-url> <schema-name-or-pointer>",
        Command.Dto or Command.DtoAll or Command.DtoDependencies => """
            Usage  api-emmet dto --spec <path-or-url> <schema-name-or-pointer> [options]
                   api-emmet dto-dependencies --spec <path-or-url> <method> <operation-id-or-route> [options]
                   api-emmet dto-all --spec <path-or-url> [options]

            --profile <id> --pack <id> --pack-dir <directory> --serializer <name> --template-options <json>

            DTO options
              --namespace <name>      Defaults to ApiEmmet.Generated.
              --naming <style>        PascalCase (default) or Preserve.
              --suffix <text>         Append a suffix to model names.
              --collection <kind>     Array (default) or List.
              --layout <kind>         SingleFile (default) or MultipleFiles.
              --scope <scope>         All (default), Request, or Response for dto-dependencies.
              --output <file>         Write one file.
              --output-dir <dir>      Write generated filenames into a directory.
              --overwrite            Allow replacing regular output files.
              --no-xml               Omit XML comments.
              --no-attributes        Omit optional serialization attributes.
            """,
        _ => """
            API Emmet generates C# HTTP client code from OpenAPI specifications.

            Usage  api-emmet <command> [options]

            Commands
              list       List endpoints in a specification.
              inspect    Show metadata for an operation.
              expand     Generate code from an abbreviation.
              validate   Validate a specification.
              profiles   List or inspect generation profiles and dependencies.
              templates  List templates, inspect, scaffold, validate or reload packs.
              security   Show authentication schemes and OAuth flow metadata.
              schema-list, schema-inspect  Discover and inspect component schemas.
              dto, dto-dependencies, dto-all  Generate C# DTOs.

            Use --spec (-s) with a JSON/YAML path or HTTP(S) URL.
            Use api-emmet <command> --help for command details.
            """
    };
}
