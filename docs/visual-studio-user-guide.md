# API Emmet for Visual Studio 2026

For the 13C.3 candidate follow the [installer instructions](visual-studio-installation-guide.md) and [required experimental registration refresh](release-installation-certification-report.md) after servicing. If detection is unresolved, choose the generation profile explicitly.

In the 13C.2 build, changing the solution configuration or platform invalidates a pending preview or output plan. Close and start again after a switch. Check the detected target, dependencies and active pack in Configure. Screen readers can identify the read-only preview as Generated source. Review [manual checks](release-manual-signoff-checklist.md).

Internal x64 development build, version 0.5.0. This package uses the classic Visual Studio SDK. Use a disposable development solution and the experimental instance only.

## Build and deploy

Use a Windows x64 machine with Visual Studio 2026 extension development tools, the Framework 4.7.2 developer pack, .NET 10 SDK support and Node 22.22 or later. In Developer PowerShell at the repository root, run the following with the experimental instance closed. Use an approved suffix reserved for this work. Deployment writes to that hive. The probe is unnecessary.

~~~powershell
node extensions/visualstudio/packaging/stage.mjs
$project = 'extensions/visualstudio/src/ApiEmmet.VisualStudio/ApiEmmet.VisualStudio.csproj'
msbuild $project /restore /t:Rebuild /p:DeployExtension=false
dotnet test extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests
pwsh -File extensions/visualstudio/packaging/verify.ps1
$suffix = 'ApiEmmet13B'
msbuild $project /p:DeployExtension=true /p:VSSDKTargetPlatformRegRootSuffix=$suffix
& "$env:VSINSTALLDIR\Common7\IDE\devenv.exe" /RootSuffix $suffix /Log
~~~

Check each command for success before continuing. Restage after server or template changes. The [extension README](../extensions/visualstudio/README.md) describes the independent consumer build. The checked development VSIX is under artifacts/visualstudio. Avoid double-click installation, primary deployment and hive resets.

## First session

1. Open a saved local solution. In **Tools → API Emmet**, select **Enable API Emmet for Current Solution**. Check the solution path before accepting. **Backend Status** and **Show Output** show lifecycle events. Wait for Ready.
2. Choose **Load Specification**. Select a local JSON, YAML or YML file. The picker selects a candidate for validation. Check the displayed path, type an alias and choose **Authorize and load** to allow parsing and explicit reloads. Use 1–64 ASCII letters, digits, dots, hyphens or underscores. The server also checks the alias. Use distinct names regardless of case.
3. For a reproducible example, use tests/ApiEmmet.UnitTests/Fixtures/Compatibility/courier.json as dispatch and archive.yaml as tree. The same workflow supports ledger.yaml (Swagger 2). **List Loaded Specifications** shows the API version, counts, revision and reload state. Protocol v1 omits the OpenAPI dialect version.
4. **Browse Endpoints** or **Inspect Endpoint** opens the same picker. Select an API, type part of a route or operation ID, optionally filter the method, then select a row. Inspect parameters, body, responses, security and diagnostic codes as plain text. Search uses the server's ranking. Filtered endpoint results stop at 200. Clear filters for full paging. **Browse Schemas** and **Inspect Schema** work similarly for names, properties, references and composition.

## Authorize an HTTPS specification

Choose **Load HTTPS Specification**. The first use asks to restart the backend with HTTPS support. This clears loaded sources, template grants and settings. Enter a unique alias and an absolute HTTPS URL without credentials, query or fragment. Choose **Review destination**, check the normalized address and approve one request. Reload requires fresh approval. Declining makes no request. Ordinary restart restores local-only policy.

Choose only trusted destinations. Addresses can resolve to local or private networks. Redirects, automatic synchronization, authenticated retrieval and external references are unsupported. A rejected certificate requires a correctly trusted endpoint. Do not disable verification. A failed reload normally leaves the last valid catalog entry intact.

## Customize generation

1. Choose **Scaffold Template Pack** to create a starter. Supply an ID, display name, profile and mode. Complete pack is the default. DTO and enum support are grouped. Inspect the file list and source in **Preview scaffold**. Enter an existing empty absolute folder, choose **Review folder** and check every path before **Authorize and create**. The complete source tree is necessary even for restricted modes. Creation grants no template access.
2. In **Manage Template Packs**, inspect built-ins or choose **Select manifest** and select manifest.json in a dedicated local directory. Only template files and the manifest belong there. Choose **Authorize and validate** to allow reading that root. Review the manifest, dependencies and compatibility before **Load or reload**. Use this same sequence after edits. A replaced root requires unloading and fresh approval.
3. One pack applies at a time. Select a compatible profile and entry for the request. Unsupported operations require another template, profile or pack. **Unload / built-ins** restores the profile templates. A template can generate undesirable source even if valid. Never run unreviewed output.

## Complete an abbreviation

In **Tools → Options → API Emmet → Completion**, **Enable API Emmet completion** defaults on and **Automatically suggest after api: and separators** defaults off. These are per-user IDE preferences. Disabling completion overrides automatic triggering. Neither preference grants access. The active solution must still be authorized with a ready backend and loaded API.

Start on an otherwise blank line in an editable C# file. Type `api:` and run **Edit → IntelliSense → List Members** using your keymap's binding. With automatic suggestions enabled, typing the colon can open the list. Select one segment, then type the next colon. Use List Members again if the IDE closes the list. Native filtering and Backspace refine a segment. Escape dismisses the current list.

| Already typed | Example choice with the sample aliases |
| --- | --- |
| `api:` | dispatch, tree or GET |
| `api:dispatch:` | GET, POST or dto |
| `api:dispatch:get:` | fetch_dispatch or /dispatches/{tracking_id} |
| `api:dispatch:get:fetch_dispatch:` | csharp-service or csharp-inline |
| `api:dispatch:get:fetch_dispatch:csharp-service:` | with-dtos |
| `api:dispatch:dto:` | DispatchRecord |
| `api:dispatch:dto:DispatchRecord:` | model |

Tab can accept a segment according to the native editor settings. **Only Expand Abbreviation or Preview Generated Code starts generation from the editor.** The default and only expansion behavior is preview. No direct insertion or Tab generation setting is exposed. After insertion, Undo once restores the completed abbreviation. Earlier segment choices belong to the native editor's history.

If suggestions are missing, check Backend Status, aliases, options, the active document and the caret position. Use an explicit alias for ambiguous names. Comments, strings, generated file conventions, projections, virtual space, selections and documents over 262,144 UTF-16 units are excluded. Narrow the prefix or use Browse for unusual names or longer result lists. Stale or timed-out requests return silently. After restart select the files again.

## Choose the target and generate

Check the project and framework shown for the active C# document. A single supported owner and target can select csharp-net10 for C# 14 and System.Text.Json or csharp-net472 for C# 7.3 and Newtonsoft.Json 13.0.4. Select a profile yourself for ambiguous, linked, unsaved or unsupported contexts. An explicit choice does not establish compatibility.

**Select Generation Profile** and **Select Template** share a dialog. **Use for session** overrides detection until restart, solution close or **Use automatic profile**. A per-request selection takes priority over both. An abbreviation suffix takes precedence over the session template. For short forms confirm the entry in the request dialog. DTO rendering uses the chosen built-in pack.

Open a C# editor, put the caret within an abbreviation or select its exact text, then run **Expand Abbreviation** from Tools or the editor menu. **Preview Generated Code** uses the same review step. Assign a shortcut to **Tools.ExpandAbbreviation** in Tools → Options → Environment → Keyboard. Tab and Enter are unchanged.

~~~text
api:get:fetch_dispatch
api:dispatch:get:fetch_dispatch:csharp-service
api:dispatch:get:/dispatches/{tracking_id}:csharp-inline
api:dispatch:dto:DispatchRecord:model
api:dispatch:post:stage-dispatch:csharp-service:with-dtos
~~~

For a qualified method include the template. The four-field method form reserves its last field for the template. Resolve ambiguous IDs with the alias and exact route. Examples depend on the loaded catalog.

Alternatively choose **Generate** from an inspected endpoint. Select **Include DTOs** with csharp-service to review a combined client. **Generate DTO** starts with a schema. **Generate Endpoint DTO Dependencies** asks the server for applicable models.

### Configure a request

- Inspect the effective security inherited or overridden by this operation. AND means supply every listed scheme. For OR, select one supported branch, including anonymous where offered. Credential provider generates per-request HTTPS authentication. Your application supplies key values, Basic credentials or externally acquired tokens. Single branches can also use a request callback or configured handler. Never enter credentials in a specification or abbreviation.
- Required headers stay enabled. Include or exclude all optional headers together. Check serialization, descriptions and conflicts with authentication. No header values are collected.
- Confirm a sole supported format or choose between declared request and success formats. JSON, plain text, forms, multipart and binary depend on backend support. For upload streams use preserve to keep them open or transfer to allow disposal. For streaming downloads use destination for a caller stream or owned for a disposable result. Metadata is optional. No network transfer occurs during generation.
- Choose **Back** to change choices and generate a fresh preview. Reopen after changing projects or documents. Inspect the referenced assemblies and packages before copying.

## Review and insert

Choose **Preview**. Read the generation details and check the profile, referenced types, namespaces and dependencies. Standalone fragments can require existing application types. Use combined generation to include models. Untrusted descriptions and generated source should be reviewed before use.

Select a source from the file list and use **Copy source**. Copy each required companion separately. There is no automatic project modification, save, execution or dependency installation. Incomplete or multi-file previews disable insertion. For a single complete result, **Insert** replaces only the abbreviation or inserts at the original empty caret for browser commands. Undo once to restore the prior buffer. Close cancels pending work. Avoid moving the caret, changing selections, switching documents or modifying the buffer while reviewing. Use copy when no safe direct, writable C# target exists.

## Batch generation and reviewed files

In **Browse Schemas**, choose one alias. Search or page through results and choose **Add / remove** for each schema to include, up to 64. Switching aliases clears the selection. **Generate selected** resolves dependencies together. **Generate all** includes supported inline payloads. Inspect unsupported diagnostics. Browse Endpoints also supports search by route and filtering by HTTP method.

For complete DTO or combined output, inspect the proposed sources. Enter an existing absolute local directory in **Existing output folder**. Choose **Review folder** and check the full plan. Any conflict blocks the whole action. Choose another folder to avoid overwriting existing files. **Authorize and create** applies only to this plan. Use Back to reconfigure. Loose method fragments remain editor or clipboard output.

Close requests cancellation at a file boundary. Check the report carefully because already-created files remain. Never assume rollback. Verify SDK compile inclusion, especially when default items are disabled. For traditional or excluded files use **Add → Existing Item** and verify Build Action is Compile. No project edits or builds are automatic. See [filesystem safety and recovery](visual-studio-filesystem-safety.md).

## Recovery

- **Reload Specifications** reloads the selected alias. An ordinary parse failure retains its last successful revision. If the editor replaced the file while saving, unload and select it again. **Unload Specification** removes the selected alias.
- If a path fails, check for a local fixed drive, supported extension, UTF-8, an accessible file within 16 MiB or the advertised lower limit, and no reparse points or conflicting writes. UNC, links and external references are unsupported.
- If disconnected, timed out during mutation or uncertain about state, inspect Backend Status and use **Restart Backend**. Re-select sources and settings. Close the solution to revoke the session. A new solution requires fresh consent.
- If a command is unavailable, check the session, loaded aliases, required capabilities and direct C# view. For generation failures inspect the endpoint or schema and choose supported settings. Large responses may exceed the transport bound.
- Deferred features include direct and Tab generation, persistent exploration, OAuth login, automatic project inclusion, overwrites and public installation. See the [advanced validation matrix](visual-studio-advanced-customization-validation-matrix.md).
