

After a backend interruption, retry completion and check which local APIs are available. Workspace Trust is required. Review a DTO destination again if its identity changes. Declining a conflict prompt leaves the existing files intact.
# API Emmet for VS Code

Internal Windows x64 candidate 0.1.0 for desktop Code ^1.96.0. Verify the downloaded SHA-256 against a trusted record. In an isolated profile choose Extensions → … → Install from VSIX, then verify api-emmet.api-emmet in Installed. Use local files while remote policy is pending. The included backend runs locally. Review generated code and project dependencies before compiling. Use the same profile for upgrades or Uninstall, then reload and verify the installed version after reinstall. Workspace Trust and configured sources may persist in Code.

The client caps backend responses at 16 MiB and retires broken connections, including unanswered request overload. Reconnect and review loaded sources after a timeout. Select a private, stable DTO directory. Replacing the directory invalidates approval. Existing files still require explicit overwrite confirmation. Use a fresh directory for validation.

Browse OpenAPI operations, inspect their contracts, and generate C# with API Emmet abbreviations. The VSIX includes a self-contained .NET 10 backend and its templates.

## Use API Emmet

Install the VSIX for your platform in desktop VS Code. In a trusted workspace, run **API Emmet: Load Specification** and select a JSON or YAML file. If you load the SampleApi capture under the alias `weather`, you can try `api:weather:GET:GetAlertSeverities:csharp-inline` in a C# file. Run **API Emmet: Expand Abbreviation** or select a completion. Use **API Emmet: Browse Endpoints** to inspect an operation or preview generated C#.

Local specifications work offline. Each HTTPS download requires approval. The extension displays diagnostics for operations its templates cannot generate.

Use **API Emmet: Generate DTO** to pick a model, or **Generate Method with DTOs** for a complete C# service file and its dependencies. In an empty C# editor, try `api:weather:dto:WeatherForecast:model`. The DTO commands can preview code and save one or more files to a local output directory.

Use **Inspect Endpoint** to view headers, security alternatives, and OAuth scopes. **Preview Generated Code** and **Generate Method with DTOs** offer header and authentication choices for the generated application.

For upload and download endpoints, preview can also select media types, stream ownership, and download output. The generated application supplies the streams. Standalone code can include a companion transfer support file.

See the [installation guide](https://github.com/bigguy96/api-emmet/blob/main/docs/installation.md) for prerequisites, installation, and uninstall steps.

## Generation profiles and template packs

Use **API Emmet: Select Generation Profile** to choose .NET 10 or .NET Framework 4.7.2 and see required dependencies. The status bar shows the profile for C# editors. Set `apiEmmet.detectFramework` to true and clear `apiEmmet.generationProfile` for automatic suggestions. Ambiguous projects prompt during generation. The backend never builds the consumer project.

**Create Custom Template Pack** copies a built-in pack into a new folder. Add the absolute path of that folder to `apiEmmet.templateDirectories`. Workspace paths require trust and a separate prompt. Use **Validate Custom Templates**, **Reload Templates**, **Browse Templates**, **Inspect Template**, **Select Template Pack** and **Preview Generated Code** from the command palette. Clear `apiEmmet.templatePack` to follow profile defaults again. Validation checks templates. Review the output and compile it in your target project before using it.

Set `apiEmmet.dtoNamespace`, `dtoNaming`, `dtoSuffix`, `dtoCollection`, `dtoDocumentation`, `serializer` and `templateOptions` under the same prefix. Keep secrets out of template options. The legacy profile requires System.Net.Http and Newtonsoft.Json 13.0.4.
