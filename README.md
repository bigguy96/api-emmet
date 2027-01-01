# API Emmet

Internal Windows x64 candidates are available for isolated validation. Read the [distribution decision](docs/release-distribution-report.md), [VS servicing step](docs/release-installation-certification-report.md) and [Code guide](docs/vscode-installation-guide.md) before use. Public distribution remains blocked.

See the [13C.2 IDE host assessment](docs/release-host-validation-report.md) and [maintainer sign-off](docs/release-manual-signoff-checklist.md) before packaging. Match the recorded hashes because version numbers were retained.

The [13C.1 release assessment](docs/release-validation-report.md) covers the shared engine, CLI and both editors. The Windows builds are unsigned internal validation artifacts. Use reviewed synthetic inputs and private output folders.

[Visual Studio 2026 internal extension](extensions/visualstudio/README.md) · [User guide](docs/visual-studio-user-guide.md) · [Validation](docs/visual-studio-advanced-customization-report.md). Complete segments in native C# IntelliSense, then run **Expand Abbreviation**. Version 0.5.0 adds authorized packs, HTTPS specifications, batch DTOs and [reviewed create-new files](docs/visual-studio-filesystem-safety.md).

[Visual Studio 2026 design](docs/visual-studio-architecture.md) · [13B implementation plan](docs/visual-studio-implementation-plan.md). Keep the VS Code and Visual Studio development archives separate.

[December 2026 platform validation](docs/comprehensive-validation-report.md) · [Compatibility](docs/api-compatibility-report.md) · [Visual Studio readiness](docs/visual-studio-readiness-assessment.md)

Use a final URL for CLI specification downloads. The default client declines redirects. Only enable custom template directories you trust. Review generated code before building it.

API Emmet turns OpenAPI specifications into C# HTTP client code and DTOs through a VS Code extension and a .NET 10 CLI.

The default output targets .NET 10. Use `--profile csharp-net472` or **API Emmet: Select Generation Profile** for C# 7.3 and Newtonsoft.Json. See [profiles, pack authoring and sample consumers](docs/template-packs.md) for dependencies, framework detection and the rendering context.

## Install in VS Code

API Emmet 0.1.0 was validated on **Windows x64** with desktop VS Code. Download the matching workflow artifact or [build the VSIX](docs/packaging.md). In the Extensions view, choose **Install from VSIX…**, or install the local file from the command line.

~~~sh
code --install-extension artifacts/vsix/api-emmet-0.1.0-win32-x64.vsix
~~~

The extension bundles its .NET backend. Local JSON and YAML processing works offline and requires only VS Code on the installation machine. Windows ARM64, Linux x64 and ARM64, and macOS x64 and ARM64 have packaging targets with installation validation pending.

In a trusted workspace, use **API Emmet: Load Specification** to load `tests/ApiEmmet.UnitTests/Fixtures/SampleApi.openapi.json` under the alias `weather`. In a C# file, expand `api:weather:GET:GetAlertSeverities:csharp-inline` or `api:weather:GET:GetLocationCountries:csharp-service`. **API Emmet: Browse Endpoints** exposes inspection, template preview, and generation diagnostics.

HTTPS specification loading requires approval. Configure the `HttpClient` base address in your C# project. Method-only generation can use your own DTOs, and combined generation includes supported DTOs. The installation guide covers uninstalling in VS Code and with `code --uninstall-extension api-emmet.api-emmet`. [Installation](docs/installation.md) · [Compatibility](docs/api-compatibility-report.md)

## Generate DTOs

Use **API Emmet: Generate DTO** to pick a schema, or **Generate Method with DTOs** to generate a service method with its dependencies. With the `weather` alias loaded, use `api:weather:dto:WeatherForecast:model` in an empty C# editor.

~~~sh
dotnet run --project src/ApiEmmet.Cli -- dto --spec tests/ApiEmmet.UnitTests/Fixtures/SampleApi.openapi.json WeatherForecast
dotnet run --project src/ApiEmmet.Cli -- expand --spec tests/ApiEmmet.UnitTests/Fixtures/SampleApi.openapi.json api:GET:GetWeatherForecast --with-dtos
~~~

[DTO workflow and options](docs/dto-generation.md) · [C# schema mappings](docs/schema-type-mapping.md) · [DTO validation](docs/dto-validation-report.md)

## Generate file transfers

API Emmet generates multipart and raw binary uploads, URL-encoded forms, text requests, and streaming downloads. Choose media types and transfer options in **Preview Generated Code** or **Generate Method with DTOs**. The generated application supplies streams and decides where downloaded bytes go.

Run SampleApi and use its printed address to load `/openapi/transfers.json`. For example:

~~~sh
dotnet run --project src/ApiEmmet.Cli -- expand --spec http://localhost:5000/openapi/transfers.json api:POST:UploadDocument --with-dtos
dotnet run --project src/ApiEmmet.Cli -- expand --spec http://localhost:5000/openapi/transfers.json api:GET:DownloadPdf --download-metadata --with-dtos
~~~

[File uploads](docs/file-uploads.md) · [File downloads](docs/file-downloads.md) · [Media types](docs/media-type-support.md) · [Transfer validation](docs/file-transfer-validation-report.md)

## Generate headers and authentication

API Emmet generates required and optional header arguments from the specification. In VS Code, select **Preview Generated Code** or **Generate Method with DTOs** to choose header and authentication options. Use **Inspect Endpoint** to see effective security alternatives and OAuth scopes.

~~~sh
dotnet run --project src/ApiEmmet.Cli -- security --spec tests/ApiEmmet.UnitTests/Fixtures/Authentication.yaml
dotnet run --project src/ApiEmmet.Cli -- expand --spec tests/ApiEmmet.UnitTests/Fixtures/Authentication.yaml api:POST:Publish --with-dtos --auth CredentialProvider --auth-alternative 0
~~~

The generated application supplies credentials through a callback, its configured `HttpClient`, or an asynchronous provider. [Authentication workflows](docs/authentication.md) · [Header serialization](docs/header-parameters.md) · [Scheme support](docs/security-scheme-support.md) · [Validation](docs/authentication-validation-report.md)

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

## Develop the VS Code extension

With Node.js 24, npm, and the .NET 10 SDK installed, open this repository in VS Code, run `npm --prefix extensions/vscode ci --ignore-scripts`, and press **F5** with **API Emmet Extension** selected. The launch tasks build both the TypeScript client and the .NET 10 backend.

In the Extension Development Host, run **API Emmet: Load Specification** and select `tests/ApiEmmet.UnitTests/Fixtures/SampleApi.openapi.json`. Use the alias `weather`. In a C# file, type `api:weather:GET:GetAlertSeverities:csharp-inline` and run **API Emmet: Expand Abbreviation**, or accept an API Emmet suggestion with Tab. **API Emmet: Browse Endpoints** lists all 27 operations and previews generated code.

See the [VS Code extension guide](docs/vscode-extension.md) for prerequisites, commands, configuration, and development tests.
