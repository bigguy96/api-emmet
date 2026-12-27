# Visual Studio 2026 extensibility comparison

Research date 2026-12-27. These are documented capabilities and design judgments. No Visual Studio process was available for verification.

Microsoft recommends [VisualStudio.Extensibility for new development](https://learn.microsoft.com/en-us/visualstudio/extensibility/visualstudio.extensibility/extensibility-models?view=visualstudio) but explicitly excludes out-of-process IntelliSense providers. That exclusion determines the choice for an existing C# editor. [Installation guidance](https://learn.microsoft.com/en-us/visualstudio/extensibility/visualstudio-extensibility/get-started/install-tools?view=visualstudio) lists 17.9 as the minimum for that SDK and recommends 2026 version 18.11+ for modern templates.

| Requirement | VisualStudio.Extensibility out of process | Traditional VSSDK in process | Hybrid in process | LSP client |
| --- | --- | --- | --- | --- |
| Runtime and VSIX | Modern .NET, ServiceHub, modern template | Framework, AsyncPackage and MEF assets | Framework, modern contributions plus VSSDK bridge | Requires hosting extension and separate language service |
| Active C# view, text and versions | Async snapshots and cooperative edits | Native view, text buffer, snapshot versions | Native via bridge | Document synchronization only |
| Progressive suggestions and details | No native IntelliSense provider | MEF async source and descriptions, C# participation to test | Same via MEF | Completion and resolve for a language server's own language |
| Commit, Tab, Enter | Explicit command possible | Synchronous commit contract, use native keys | Same native constraints | Language client owns key behavior |
| Replacement and undo | Atomic edit batches, exact undo grouping unverified | Buffer edit and explicit undo transaction | Same via VSSDK | Client-dependent workspace edits |
| Solution events and evaluated target | Query APIs, coverage of classic projects unverified | Shell events and hierarchy, property availability varies | Both API sets | Workspace folders insufficient |
| Commands, shortcuts, menus, options and tool windows | Contributions, remote UI | VSCT, options pages and native WPF | Either, avoid duplicate registrations | Separate shell work |
| Startup, cancellation, diagnostics | Async contributions and tracing | Background package initialization, tokens, ActivityLog and Output | Two composition models | Protocol cancellation and tracing plus client lifecycle |
| Child process | Host must manage stdio and shutdown | Same, keep work off UI thread | Same | Would need an additional protocol adapter |
| Decision | Fallback for command-only scope | **Selected** | Viable if a modern contribution justifies it | Reject for C# augmentation |

[Microsoft's LSP guidance](https://learn.microsoft.com/en-us/visualstudio/extensibility/adding-an-lsp-extension) excludes extending existing languages such as C#. API Emmet speaks private JSON-RPC, without LSP document synchronization. [AsyncPackage](https://learn.microsoft.com/en-us/visualstudio/extensibility/how-to-use-asyncpackage-to-load-vspackages-in-the-background) handles background shell initialization. [Editor MEF](https://learn.microsoft.com/en-us/visualstudio/extensibility/managed-extensibility-framework-in-the-editor) composes providers. Neither replaces the other. The [modern editor model](https://learn.microsoft.com/en-us/visualstudio/extensibility/visualstudio-extensibility/recipes/editor/editor?view=visualstudio) remains a reasonable command-only alternative.

## Compatibility basis

Microsoft's [2026 API compatibility rules](https://learn.microsoft.com/en-us/visualstudio/extensibility/visualstudio-extensibility/how-it-works/models/vssdk-and-compatibility?view=visualstudio) support 17.x and 18.x API baselines and evaluate the minimum installation target. The [2026 release notes](https://learn.microsoft.com/visualstudio/releases/vs18/release-notes) identify 18.12 as the first 2026-specific VSSDK. No 18.12-only API is required here. Start with the [17.14 package baseline](visual-studio-development-setup.md) on 2026 x64. A 17.x API reference proves the contract, not composition with Roslyn on a specific build. Verify MEF discovery, commit routing and undo before promising automatic completion. See [ADR 001](adr/001-extensibility.md).
