# API Emmet

API Emmet is a .NET 10 command-line tool that turns OpenAPI specifications into C# HTTP client code using abbreviations and Scriban templates.

## Run the CLI

From the repository root, use the .NET 10 SDK to run the help or tests.

~~~sh
dotnet run --project src/ApiEmmet.Cli -- --help
dotnet build ApiEmmet.sln
dotnet test ApiEmmet.sln
~~~

## Generate code from SampleApi

Start the sample in one terminal. Its Swagger UI is available at [http://localhost:5253/swagger](http://localhost:5253/swagger).

~~~sh
dotnet run --project samples/SampleApi --launch-profile http
~~~

In a second terminal, discover the templates, validate the live OpenAPI document, and examine an operation before generating code.

~~~sh
dotnet run --project src/ApiEmmet.Cli -- templates
dotnet run --project src/ApiEmmet.Cli -- validate --spec http://localhost:5253/openapi/v1.json
dotnet run --project src/ApiEmmet.Cli -- list --spec http://localhost:5253/openapi/v1.json
dotnet run --project src/ApiEmmet.Cli -- inspect --spec http://localhost:5253/openapi/v1.json GET GetAlertSeverities
dotnet run --project src/ApiEmmet.Cli -- expand --spec http://localhost:5253/openapi/v1.json "api:GET:GetAlertSeverities" --output GetAlertSeverities.cs
~~~

The last command writes a complete service method. Place it inside a C# class and call it with an `HttpClient` whose base address ends in `/`, for example `http://localhost:5253/`. The method returns `string[]`. Operations that return named object schemas use the corresponding DTO types in your project.

You can use the captured SampleApi JSON to try the same commands with the sample server stopped. `--spec` also accepts local YAML files and HTTP(S) specification URLs.

~~~sh
dotnet run --project src/ApiEmmet.Cli -- list --spec tests/ApiEmmet.UnitTests/Fixtures/SampleApi.openapi.json
dotnet run --project src/ApiEmmet.Cli -- expand --spec tests/ApiEmmet.UnitTests/Fixtures/SampleApi.openapi.json "api:GET:GetAlertSeverities:csharp-inline"
~~~

## Select an operation and template

- Use `api:method:operationId`, `api:method:operationId:template`, or `api:apiName:method:operationId:template`. Operation lookup is case-insensitive. An exact OpenAPI route such as `/api/subscriptions/{id}` can replace the operation ID.
- For the named form, the CLI derives the API alias from the document title by removing whitespace, control characters, and colons. Use `--api-name` to set a different alias.
- The default `csharp-service` template emits a method. `csharp-inline` emits code for an existing async method with the named inputs in scope.
- Use `--template <name>` to override the template in the abbreviation. Use `--template-dir <dir>` with `templates` or `expand` to select external `.sbn` files.
- `expand` writes code to stdout by default. `--output <file>` writes a new file in an existing directory. Diagnostics go to stderr.

Use `dotnet run --project src/ApiEmmet.Cli -- <command> --help` for command options.

## Shared JSON-RPC server

Editor clients and other tools can launch the .NET 10 server as a child process. It loads and caches OpenAPI specifications under aliases, searches endpoints, suggests abbreviations, and returns generated C# over stdio.

~~~sh
dotnet build ApiEmmet.sln
dotnet src/ApiEmmet.Server/bin/Debug/net10.0/ApiEmmet.Server.dll
~~~

Reserve stdout for framed messages and capture logs from stderr. The startup default allows local specifications. See the [JSON-RPC protocol](docs/json-rpc-protocol.md) for request examples and the [server architecture](docs/server-architecture.md) for HTTPS opt-in, limits, and workspace trust.

## VS Code extension

Open this repository in VS Code, run `npm --prefix extensions/vscode ci`, and press **F5** with **API Emmet Extension** selected. The launch tasks build both the TypeScript client and the .NET 10 backend.

In the Extension Development Host, run **API Emmet: Load Specification** and select `tests/ApiEmmet.UnitTests/Fixtures/SampleApi.openapi.json`. Use the alias `weather`. In a C# file, type `api:weather:GET:GetAlertSeverities:csharp-inline` and run **API Emmet: Expand Abbreviation**, or accept an API Emmet suggestion with Tab. **API Emmet: Browse Endpoints** lists all 27 operations and previews generated code.

See the [VS Code extension guide](docs/vscode-extension.md) for prerequisites, commands, configuration, and development tests.
