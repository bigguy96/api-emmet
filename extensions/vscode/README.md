
# API Emmet for VS Code

Browse OpenAPI operations, inspect their contracts, and generate C# with API Emmet abbreviations. Endpoint discovery and generation run through the shared .NET 10 backend.

Open the repository root in desktop VS Code. Install the extension dependencies with `npm --prefix extensions/vscode ci`, then press **F5** with **API Emmet Extension** selected.

In the development host, run **API Emmet: Load Specification**, select `tests/ApiEmmet.UnitTests/Fixtures/SampleApi.openapi.json`, and set the alias to `weather`. In a C# file type `api:weather:GET:GetAlertSeverities:csharp-inline` and run **API Emmet: Expand Abbreviation**. Use **API Emmet: Browse Endpoints** to search, inspect, and preview generated C#.

See the [extension guide](../../docs/vscode-extension.md) for prerequisites, configuration, shortcuts, testing, and troubleshooting.
