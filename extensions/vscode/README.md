
# API Emmet for VS Code

Browse OpenAPI operations, inspect their contracts, and generate C# with API Emmet abbreviations. The VSIX includes a self-contained .NET 10 backend and its templates.

## Use API Emmet

Install the VSIX for your platform in desktop VS Code. In a trusted workspace, run **API Emmet: Load Specification** and select a JSON or YAML file. If you load the SampleApi capture under the alias `weather`, you can try `api:weather:GET:GetAlertSeverities:csharp-inline` in a C# file. Run **API Emmet: Expand Abbreviation** or select a completion. Use **API Emmet: Browse Endpoints** to inspect an operation or preview generated C#.

Local specifications work offline. Each HTTPS download requires approval. The extension displays diagnostics for operations its templates cannot generate.

See the [installation guide](https://github.com/bigguy96/api-emmet/blob/main/docs/installation.md) for prerequisites, installation, and uninstall steps.
