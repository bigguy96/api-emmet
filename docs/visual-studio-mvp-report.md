# Visual Studio 2026 MVP · Prompt 13B.2

## Executive summary

**CONDITIONAL GO for limited 13B.3 work.** The internal Windows x64 package supports authorized local APIs, read-only browsing, explicit profile and entry selection, abbreviation and DTO previews and guarded single-source editing. Both real host insertion cases passed exact one-step Undo. The test instance released its backend on restart, interrupted reload and normal exit. No unauthorized file read, wrong-document edit, lost catalog after a rejected reload or surviving child was observed.

Keep work on the existing modal workflow until live editor fault injection and project-host checks in the [matrix](visual-studio-mvp-validation-matrix.md) pass. Do not enable background insertion, completion-driven edits or multi-file writes based on this evidence. Any failed isolation, lifetime or edit invariant blocks expansion. [Build and operation](visual-studio-user-guide.md) · [progress](visual-studio-mvp-progress.md).

## Environment and scope

2026-12-28, branch feature/visual-studio-integration, baseline 8dab9e2. Windows x64, Intel family 6 model 140, eight logical processors. Visual Studio Community 2026 18.13.2 build 18.13.12514.329, instance c9b4c91f, suffix ApiEmmet13B. Desktop MSBuild 18.13, VSSDK 17.14, net472 host adapter, SDK 11.0.101 with .NET 10 targeting support, staged self-contained .NET 10.0.16 win-x64 server. Reused the foundation stage because the server and templates were unchanged. No system installation, primary deployment, publication or source control commit.

## Foundation review and design

- Session.StartAsync previously awaited an externally captured prior lifecycle task inside a pool delegate. It now queues a continuation on TaskScheduler.Default, observes the predecessor and unwraps the owned connect operation. Launch, hashing and initialization remain off the shell thread.
- Session.WaitForIdleAsync returned the current transition across contexts. The bounded headless observer snapshots it under lock and races a 15-second timeout, reporting cancellation or failure.
- RpcClient exposed the disconnect completion task. A private transport cancellation source now signals a generation-checked owner subscription. Old owners cannot fault the replacement. These changes remove the three VSTHRD003 findings without suppression or synchronous task waits.
- AsyncPackage keeps solution events, command status, view lookup and editing on the UI thread. Commands and dialog operations use the package task factory with observed errors. Lifetime callbacks invalidate pending work. Dialog closure is queued on the UI thread. Disk checks are dispatched off-thread. Shutdown detaches the owner before waiting. An unsuccessful cooperative shutdown falls back to job disposal.
- One Catalog per handshake holds only grants, authoritative API responses, last successful reload times and settings. A change semaphore serializes mutations. A revision invalidates stale pages and previews. Four reads may run concurrently. A canceled, timed-out or malformed mutation without an authoritative answer retires that backend. No blind retry or automatic path replay occurs.
- The UI uses modal WPF windows and a native file picker. Browse and inspect share a surface. Server paging uses 20 rows. Ranked endpoint searches cap at 200 and page locally. Input is debounced 250 ms and superseded requests are canceled. Profile and template commands share a server-driven selector. No project parsing, OpenAPI graph code or local rendering engine was added.

## Security and lifecycle

Solution consent allows only local backend startup. Explicit selection pins a candidate and a second action grants parsing for the current epoch. LocalFile checks canonical fixed-drive paths, extension, file type, size, directory chain and reparse attributes with Windows handles. It denies file writes and deletion during reads and checks volume, file index and creation time on reload. In-place content updates can be explicitly reloaded. Atomic replacements require a new selection. Ordinary backend errors preserve the old document. Restart, disconnect, solution closure and revocation invalidate grants.

The managed client restricts requested methods and pack options. The server advertises remote loading disabled and the existing Core parser sets LoadExternalRefs to false. No credential input, automatic output file write or generated-code execution exists in the UI. OpenAPI text stays in plain controls. Errors use fixed guidance, diagnostics omit backend messages and output logging is limited to lifecycle events. Preview filenames are display labels only. Treat visible source and spec content as untrusted. Copy deliberately exports the selected source to the Windows clipboard.

Authentication uses the backend callback default for a single supported choice. Multiple security alternatives, transfer configuration and ambiguous media are gated. Users may explicitly request application/json. Other options remain outside this MVP. Combined generation uses service mode. DTO and companion files remain separate. Incomplete or multiple files cannot be inserted automatically.

The embedded backend inventory and job containment remain in force. The observed executable was under the experimental hive's Extensions/api-emmet/API Emmet (development)/0.2.0/backend folder. A case-sensitive path probe initially returned false because the OS supplied a lowercase path. Direct path observation resolved the discrepancy. Launch uses the assembly location and restricted PATH. No repository, PATH dotnet or solution override is used for discovery. A writable installation still permits same-user replacement between verification and execution, including replacement of the extension itself. Path-based v1 opens and Windows file identity checks also assume a trustworthy local filesystem and drive mapping. Neither the hive nor a job object constitutes a security sandbox.

## Validation

| Check | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| .NET solution | 168 | 0 | 0 |
| VS Code | 27 | 0 | 0 |
| Visual Studio including foundation | 42 | 0 | 0 |
| Total | 237 | 0 | 0 |

The existing root build reported zero warnings and errors. TypeScript build and ESLint succeeded. The final desktop extension build and headless build emitted no diagnostics. Protocol fixture checks are included in suite counts. No shared product source, CLI, VS Code extension, profile or template changed.

The host sequence used DTE and Windows UI Automation, with no human walkthrough claimed. The [matrix](visual-studio-mvp-validation-matrix.md) records the exact coverage. Both aliases loaded. Inspections, profile changes, legacy dependencies, DTO copy confirmation, restart and reload retention were observed. Real production editor operations preserved the original synthetic C# buffer after Undo. On the final run, closing the solution immediately after invoking Reload logged Revoked and ForcedStop. The child was gone. Graceful completion of that particular RPC is unknown. Normal IDE quit with an active child also left no child.

GenerationTests used the same Catalog and Preview pipeline against the staged backend. Generated sources went to ignored test output with numeric filenames. The separate tests/verify-consumers.ps1 script built each case in its own SDK project without extension or SampleApi types. Each of csharp-net10 (C# 14, .NET 10 references, System.Text.Json) and csharp-net472 (C# 7.3, Framework 4.7.2 references, System.Net.Http, Newtonsoft.Json 13.0.4) passed seven cases. Courier supplied GET with path, query and header, POST with JSON, named DTO and dependencies. SampleApi supplied PUT, DELETE and GetLocations. The method cases used combined generation. Fourteen projects compiled with zero warnings or errors. Only GetLocations was executed, successfully on both runtimes against local SampleApi at 127.0.0.1 port 51839. The extension itself never ran this code.

## Measured timings

Milliseconds, one sample per operation from the final headless run. The small input is the existing Courier fixture. The large input extends its paths with 1,000 synthetic operations. It retains the original schema set. No claim about large schema graphs follows from these numbers.

| Input | Load | Endpoint search | Schema search | Inspect | Expand | Named DTO |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1,835 bytes, 2 operations | 190.34 | 56.36 | 9.50 | 51.00 | 253.19 | 30.46 |
| 1,058,480 bytes, 1,002 operations | 181.35 | 2.37 | 1.40 | 1.22 | 6.48 | 1.81 |

These are adapter-to-backend elapsed times including transport and response processing with an initialized process. The first calls include cold paths. The second set reused the process. Server-only CPU and isolated rendering time were not measured. End-to-end UI Automation observed about 207 ms to the Copy button for DispatchRecord, 243 ms from authorization to dialog closure for the large file and 164 ms from Preview to readable HttpClient text for getParcel748. These include automation polling and differing operations. No percentile or budget certification follows.

## Package and remaining work

Unsigned internal artifact, version 0.2.0, 300 entries, **88,229,112 bytes**.

~~~text
artifacts/visualstudio/ApiEmmet.VisualStudio-mvp-win-x64.vsix
SHA-256 71199B83E81EC846A1B39608E4A8514EB01244FB48BA36E2F8BD47D0DC1503BA
~~~

The verifier checked registration, amd64 and the existing [18.0,) target range, stage hashes, runtime, modern and legacy templates, manifests, notices and selected sensitive strings. Only the adapter is shipped at the shell assembly level. The self-contained runtime includes createdump.exe and server-private threading and validation libraries. The initial development-file filter incorrectly flagged these runtime components. The corrected filter permits the server and runtime dump helper, while excluding probe, test and shell payloads. No clean-account, uninstall, signing or exhaustive credential certification was attempted.

Outstanding work includes live stale-view, untitled document, projection and accessibility checks, a real C# project host, symbolic link and malformed encoding cases, and deeper interruption timing. The alias policy is intentionally narrower than the server grammar. Protocol v1 omits OpenAPI dialect metadata and requires the template for alias-qualified methods. Full completion, custom packs, automatic targeting, advanced authentication and transfer UI, project modification, multi-file writes and public distribution remain deferred.
