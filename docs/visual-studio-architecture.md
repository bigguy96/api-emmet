# API Emmet for Visual Studio 2026

The [0.5.0 architecture](visual-studio-advanced-customization-architecture.md) adds separate per-session pack and per-request URL approvals plus [reviewed create-new output](visual-studio-filesystem-safety.md). These sections supersede earlier local-only and copy-only plans.

The [0.4.0 generation architecture](visual-studio-intelligent-generation-architecture.md) supersedes the original manual-only target and configuration plan. Explicit generation reads loaded project metadata and builds a bounded form from server inspection. Native typing remains independent.

## Prompt 13B.1 · Windows x64 foundation

The [internal adapter](../extensions/visualstudio/README.md) now implements the four session commands, authorization and process boundary. MEF is isolated in EmmetProbe. All other commands and output paths below remain design targets.

The original 13A assessment follows.

**Design, not a shipped extension.** [Research](visual-studio-extensibility-comparison.md) and [setup](visual-studio-development-setup.md) support a thin Windows x64 VSSDK adapter. [Experiments](visual-studio-feasibility-report.md) distinguish transport results from host assumptions. Start with the [implementation plan](visual-studio-implementation-plan.md).

## Ownership

```mermaid
flowchart LR
 subgraph VS["devenv · .NET Framework"]
  Editor["C# view and undo"] <--> MEF["MEF suggestions"]
  Editor <--> Commands["AsyncPackage commands and preview"]
  MEF --> Session["Session, stale guards and RPC client"]
  Commands --> Session
 end
 Session <-->|"private stdio · JSON-RPC v1"| Server
 subgraph Child["Owned child · self-contained .NET 10"]
  Server["Server and solution catalog"] --> Core["Core interpretation and generation"]
  Core --> Packs["Pack discovery and rendering"]
 end
 CLI["Separate CLI process"] -->|same Core library| Core
 Session -->|reviewed source| Consumer["Consumer project · net10.0 or net472"]
```

The CLI arrow denotes code reuse across processes. The extension never shells out to the CLI or references Core. Core owns OpenAPI, endpoint and schema resolution, abbreviation grammar, DTO graph, credentials metadata, headers, media, transfers, profile selection and rendering. The adapter handles UI context and request options. Generated projects carry no extension dependency.

## Configuration and authority

```mermaid
flowchart TD
 U["User preferences and command overrides"] --> Gate
 S["Untrusted solution, paths and project hints"] --> Gate{"Session authorized?"}
 Gate -->|No| Stop["No reads, edits or launch"]
 Gate -->|Yes| Policy["Effective configuration"]
 Install["Installed VSIX only"] --> Child["Owned server"]
 Policy --> Local["Approved files and aliases"]
 Local --> Child
 Policy --> URL{"Approve exact HTTPS URL?"}
 URL -->|Yes| Remote["Recreate with remote policy if necessary"]
 Remote --> Child
 Policy --> Trust{"Authorize custom root?"}
 Trust -->|Yes| Catalog["template/packs and template/validate"]
 Catalog --> Child
 Child --> Builtins["Built-ins or rechecked approved roots"]
 Builtins --> Preview["Review untrusted output before write"]
```

[Security design](visual-studio-security-design.md) controls both process creation and requests. See [lifecycle](visual-studio-backend-lifecycle.md), [editor and explorer](visual-studio-editor-integration.md), [protocol](json-rpc-protocol.md), [packaging](visual-studio-packaging-design.md) and [testing](visual-studio-testing-strategy.md).

## Proposed repository layout

~~~text
extensions/visualstudio/
  README.md
  src/ApiEmmet.VisualStudio/
    ApiEmmetPackage.cs  Commands.vsct  source.extension.vsixmanifest
    Backend/   RpcClient, ProcessOwner, CatalogSession
    Editor/    CompletionSource, ExpansionCommand, EditGuard
    Settings/  Options, ProjectContext, TrustDecisions, PackSelection
    UI/        Picker, Preview, Output
  tests/ApiEmmet.VisualStudio.Tests/
  packaging/   PublishBackend, VerifyArchive
~~~

Use one classic VSIX project and one headless test project initially. Keep IDE references at the package, view, project and UI edges. A package service owns the session. An editor MEF export must remain inert until activation and share the same session via a single composed accessor. Test composition on the host. Do not synchronously load the package from a completion callback.

Test framing, deadlines, document state comparisons, configuration merging, authorization, output paths and query scheduling using plain values and fake streams. Share the existing JSON examples instead of publishing a .NET client library. Only one .NET consumer needs this transport. Reconsider extraction if another independent managed client appears. Evaluate a host-compatible StreamJsonRpc reference against the fixture and receive limits before choosing a bounded stream adapter. Do not package conflicting shell dependencies.

## Decision records

- [Extensibility model](adr/001-extensibility.md)
- [Reuse the v1 server](adr/002-backend.md)
- [Own one solution session](adr/003-ownership.md)
- [Separate suggestion and expansion](adr/004-editor.md)
- [Treat settings as requests](adr/005-trust.md)
- [Resolve profiles from minimal context](adr/006-framework.md)
- [Ship a separate x64 Visual Studio artifact](adr/007-package.md)
