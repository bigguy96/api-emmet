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

            Abbreviations
              api:method:operationId
              api:method:operationId:template
              api:apiName:method:operationId:template

            An exact OpenAPI route can replace the operation ID.

            Options
              --template, -t <name>  Override the abbreviation's template. Defaults to csharp-service.
              --template-dir <dir>   Read the selected .sbn file from this directory.
              --api-name <alias>     Override the alias derived from the document title.
              --output, -o <file>    Write a new file. With no option, code goes to stdout.
            """,
        Command.Validate => """
            Usage  api-emmet validate --spec <path-or-url>

            Load and validate an OpenAPI JSON or YAML document. Print diagnostics to stderr.
            """,
        Command.Templates => """
            Usage  api-emmet templates [--template-dir <dir>]

            List bundled templates or selectable .sbn files in the specified directory.
            """,
        _ => """
            API Emmet generates C# HTTP client code from OpenAPI specifications.

            Usage  api-emmet <command> [options]

            Commands
              list       List endpoints in a specification.
              inspect    Show metadata for an operation.
              expand     Generate code from an abbreviation.
              validate   Validate a specification.
              templates  List available generation templates.

            Use --spec (-s) with a JSON/YAML path or HTTP(S) URL.
            Use api-emmet <command> --help for command details.
            """
    };
}
