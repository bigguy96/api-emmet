
# API Emmet for Visual Studio Code

The extension provides C# completions, endpoint browsing, and code expansion in desktop VS Code. It runs a single API Emmet Server child process per extension host. The editor client owns workspace configuration, prompts, and text edits. The .NET backend owns OpenAPI parsing, endpoint resolution, and code generation. Microsoft’s `vscode-jsonrpc` library uses the server’s Content-Length framing over stdin and stdout. The client negotiates protocol version 1 and forwards completion and progress cancellation. [JSON-RPC protocol](json-rpc-protocol.md) · [Server architecture](server-architecture.md)

## Install and debug from source

For the packaged release, use the [VSIX installation guide](installation.md). The installed extension defaults to the backend bundled for its platform.

Use desktop VS Code 1.96 or later, the .NET 10 SDK, and Node.js 22.13 or later with npm. Open the repository root in VS Code and run the following from its terminal.

~~~sh
npm --prefix extensions/vscode ci --ignore-scripts
~~~

Select **API Emmet Extension** in Run and Debug and press **F5**. The launch tasks build the backend and TypeScript client, then open an Extension Development Host. The host locates the Debug build at `src/ApiEmmet.Server/bin/Debug/net10.0/ApiEmmet.Server.dll`. Trust the repository when prompted. The backend starts on the first operation that needs it.

For a separately built backend, set `apiEmmet.backendPath` in VS Code **User Settings** to the absolute path of the executable or DLL on the extension host machine. DLL startup requires `dotnet` on the extension host's PATH. Keep the backend's adjacent runtime files and templates with it.

## Load SampleApi and expand code

1. Run **API Emmet: Load Specification** and select **Local file**. Open `tests/ApiEmmet.UnitTests/Fixtures/SampleApi.openapi.json` and enter `weather` as the alias.
2. Open a C# file and type `api:we`. Press **Ctrl+Space** to request suggestions when the widget is closed. Pick the alias, a method, and then an operation. To see template completions, type a colon after an exact operation ID. Tab accepts the selected API Emmet suggestion using VS Code’s normal suggestion binding. Selecting a supported operation or template expands it.
3. To expand a typed abbreviation, place the cursor within it and run **API Emmet: Expand Abbreviation**. The default shortcut is **Ctrl+Alt+E** on Windows and Linux, and **Cmd+Alt+E** on macOS. Change the binding by searching for the command in **Preferences: Open Keyboard Shortcuts**. VS Code controls Tab outside the suggestions widget.
4. Run **API Emmet: Browse Endpoints** and search for `severities`. Select **Preview Generated Code** and choose a template. Inspect the read-only preview. When browsing from a C# editor, you can choose **Insert Code** to insert at the original cursor. A single Undo reverses the generated edit.

~~~text
api:GET:GetAlertSeverities
api:weather:GET:GetAlertSeverities:csharp-inline
api:weather:GET:GetLocationCountries:csharp-service
api:weather:GET:/api/alerts/severities:csharp-inline
~~~

Use `csharp-service` inside a class and `csharp-inline` inside an async method. For a complete file with DTOs, put `api:weather:GET:GetWeatherForecast:csharp-service:with-dtos` in an empty C# editor. To generate a model alone, begin typing `api:weather:dto:WeatherFore` and select the completion. For method output configure the `HttpClient` and authentication at the call site. [DTO workflow](dto-generation.md) · [Generation coverage and limitations](validation-report.md)

## Settings

| Setting | Scope | Behavior |
| --- | --- | --- |
| `apiEmmet.backendPath` | User, machine-specific | Absolute path to a trusted backend executable or DLL. Development mode falls back to the repository Debug build. |
| `apiEmmet.specifications` | Workspace or workspace folder | An array of entries with an `alias` and either `path` or `url`. Local entries load on first backend use. Configured remote entries appear in **Load Specification** and require approval for each download. |
| `apiEmmet.requestTimeoutMs` | Window | Client deadline in milliseconds, default 20,000. The backend applies its own HTTP timeout and size limits. |
| `apiEmmet.dtoNamespace` | Window | Namespace for generated DTOs and combined service files. Defaults to `ApiEmmet.Generated`. |

For a workspace rooted at the repository, add this to `.vscode/settings.json`.

~~~json
{
  "apiEmmet.specifications": [
    {
      "alias": "weather",
      "path": "tests/ApiEmmet.UnitTests/Fixtures/SampleApi.openapi.json"
    }
  ]
}
~~~

In a multi-root workspace, folder settings resolve relative to their respective folders. Workspace-wide values resolve relative to the saved `.code-workspace` file in a multi-root workspace and the folder root in a single-folder workspace. Configured local files must resolve within their base directory, including after following links. Folder entries precede workspace-wide entries with the same alias. Use unique aliases across folders. **Reload Specifications** rereads loaded files and adds newly configured local aliases. Restart the backend after changing or removing a configured source. An unloaded configured alias remains suppressed until you load it explicitly or reopen the editor window.

## Commands

| Command | Use |
| --- | --- |
| **API Emmet: Load Specification** | Pick a local JSON or YAML file, or approve a remote HTTPS download. |
| **API Emmet: Reload Specifications** | Refresh loaded specifications and approve or skip each remote reload. |
| **API Emmet: Unload Specification** | Choose the alias to remove. The picker shows operation counts. |
| **API Emmet: Browse Endpoints** | Choose an API or search across all APIs, then inspect details, preview generated code, or see unsupported-generation diagnostics. |
| **API Emmet: Inspect Endpoint** | Open a read-only view of parameters, request and response content, and authentication metadata. |
| **API Emmet: Expand Abbreviation** | Replace the abbreviation at the cursor using the selected or explicit template. |
| **API Emmet: Browse Schemas** | Search component names across loaded API aliases and open schema details. |
| **API Emmet: Inspect Schema** | Open a read-only view of a component's types, properties, and composition flags. |
| **API Emmet: Generate DTO** | Select a component and generate its model and dependencies. |
| **API Emmet: Generate Endpoint DTOs** | Select an endpoint and generate request, response, or both sets of DTOs. |
| **API Emmet: Generate All DTOs** | Select an alias and generate supported named and inline models. |
| **API Emmet: Generate Method with DTOs** | Generate the bundled service method with its DTOs. |
| **API Emmet: Select Template** | Set the default template for this workspace. An explicit template in an abbreviation takes precedence. |
| **API Emmet: Restart Backend** | Restart the child process and restore local specifications. |
| **API Emmet: Show Output** | Open the API Emmet diagnostics channel. |

## Headers and authentication in the editor

Use **Inspect Endpoint** to read effective headers, required scopes, available security alternatives, and provider diagnostics. In **Browse Endpoints**, choose **Preview Generated Code** and choose a template. The extension offers optional-header and authentication choices when they apply. **Generate Method with DTOs** offers the same choices. If the provider strategy has several alternatives, choose the required combination or an explicit anonymous alternative.

Abbreviation expansion and autocomplete retain their existing syntax and use the callback strategy by default. The editor sends strategy, alternative index, and header options to the server. The generated application supplies credentials through its own provider or configured HTTP client. [Authentication workflows](authentication.md) · [Header serialization](header-parameters.md)

## File transfers in the editor

**Browse Endpoints** identifies file upload and download operations. Inspection shows multipart fields, file arrays, required fields, supported request and response media types, and diagnostics. **Preview Generated Code** and **Generate Method with DTOs** offer media choices, upload stream ownership, download output, and response metadata where applicable.

Standalone upload or owned-download snippets can ask the user to preview a generated support file. Keep one copy of that file alongside the calling project, or use combined output to generate the support types with the DTOs. Abbreviations continue to expand with default options when the declared media are compatible. Use preview for ambiguous media choices. The generated application's caller selects source and destination streams. [Media types](media-type-support.md)

## Security and troubleshooting

- In Restricted Mode, **Show Output** is available. Trust the workspace before using the backend, autocomplete, or configured specifications.
- Approve each HTTPS download or reload only if you trust the displayed origin. The backend rejects redirects, user information, queries, and fragments. A restart or process failure requires explicit approval to restore remote specifications. Use local captures for plain HTTP SampleApi servers.
- Workspace settings can select specifications. Only machine User Settings can override the backend path. The client uses the backend’s installed templates and never executes generated code. Output logs contain lifecycle messages and diagnostic counts and omit free-form backend text, specification contents, URLs, and generated code.
- If startup fails, use **Show Output**, verify the .NET installation from the extension host environment, and check the configured DLL or executable. After building or fixing the path, use **Restart Backend** or retry the command. On an unexpected exit, the next request reconnects and restores local specifications.
- If a manually loaded file was temporarily unavailable during recovery, use **Reload Specifications** after it reappears. An expansion is canceled if the active editor, cursor, or document changes while generation is pending.
- If an operation appears with generation diagnostics, inspect its OpenAPI metadata. The .NET generator determines which schemas, authentication schemes, and media types it can project. Endpoint search shows up to 100 results per query. Narrow the query when needed.
- DTO commands offer file preview after choosing a layout. A single generated file can be inserted into the original empty C# editor. Select a local directory to save multiple files. If regular files already exist, confirm their filenames before replacing them.
- The initial editor integration targets C# files and one insertion at a time. Inline route abbreviations are limited to characters the editor can distinguish from surrounding C# punctuation. Use the operation ID or the endpoint browser for routes that contain delimiters. There is no web-extension build or bundled backend distribution.

## Run the tests

From the repository root, run the following after installing npm dependencies.

~~~sh
dotnet build ApiEmmet.sln
dotnet test ApiEmmet.sln
npm --prefix extensions/vscode run build
npm --prefix extensions/vscode run lint
npm --prefix extensions/vscode test
~~~

The Node suite starts SampleApi and loads its live OpenAPI document over the real .NET server connection. It covers framing, local loading, search, inspection, suggestions, expansion, cancellation, timeouts, and process recovery. To include the optional real HTTPS case, set `API_EMMET_TEST_REMOTE_URL` to an approved public HTTPS specification. The default run makes no remote specification requests.

To run the VS Code smoke test, set the `VS_CODE_EXECUTABLE` environment variable to the desktop application binary and run `npm --prefix extensions/vscode run test:host`. The runner starts a temporary Development Host with a live SampleApi capture. Set `API_EMMET_TEST_RESTRICTED=1` to run the Restricted Mode case. See the [integration validation report](vscode-validation-report.md) for automated coverage, timings, and manual UI checks.

## Generation profiles and template packs

Use **API Emmet: Select Generation Profile** to choose .NET 10 or .NET Framework 4.7.2 and see required dependencies. The status bar shows the profile for C# editors. Set `apiEmmet.detectFramework` to true and clear `apiEmmet.generationProfile` for automatic suggestions. Ambiguous projects prompt during generation. The backend never builds the consumer project.

**Create Custom Template Pack** copies a built-in pack into a new folder. Add the absolute path of that folder to `apiEmmet.templateDirectories`. Workspace paths require trust and a separate prompt. Use **Validate Custom Templates**, **Reload Templates**, **Browse Templates**, **Inspect Template**, **Select Template Pack** and **Preview Generated Code** from the command palette. Clear `apiEmmet.templatePack` to follow profile defaults again. Validation checks templates. Review the output and compile it in your target project before using it.

Set `apiEmmet.dtoNamespace`, `dtoNaming`, `dtoSuffix`, `dtoCollection`, `dtoDocumentation`, `serializer` and `templateOptions` under the same prefix. Keep secrets out of template options. The legacy profile requires System.Net.Http and Newtonsoft.Json 13.0.4.

## Stabilization checks · 2026-12-27

Explicit generation targets require a profile-aware backend. If your configured backend is older, update it or clear the override to use the packaged backend. Large detection payloads fall back to manual selection when the encoded XML would exceed the default request budget. The transport also checks the negotiated limit before writing.

Set API_EMMET_TEST_PROFILES=1 for the isolated multi-root Development Host test. It opens a saved C# document under a classic 4.7.2 project alongside a separate .NET 10 root and renders with a synthetic user-approved custom pack. Run with the other host mode flags cleared. See [editor coverage and manual gaps](regression-test-matrix.md).
