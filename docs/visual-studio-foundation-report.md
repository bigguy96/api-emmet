# Visual Studio 2026 foundation · Prompt 13B.1

> Historical evidence for 13B.1. The [MVP report](visual-studio-mvp-report.md) supersedes the feature inventory and warning disposition for version 0.2.0.

## Executive summary

**CONDITIONAL GO for 13B.2 local specification management.** Visual Studio loaded the classic Framework adapter in a dedicated experimental hive. The four commands, deny-by-default activation, managed handshake, restart, independent process ownership and forced host exit were exercised. The public surface cannot load a spec, generate code or write files. EmmetProbe is a separate development experiment. The package is unsigned and intended for internal development only.

## Environment

The starting branch was feature/visual-studio-integration at a81f7bb. The 13A assessment predates this installation.

| Item | Verified in this run |
| --- | --- |
| Host | Windows x64, Visual Studio Community 2026 18.13.2, build 18.13.12514.329, instance c9b4c91f |
| Installation | C:\Program Files\Microsoft Visual Studio\18\Community |
| Visual Studio setup | CoreEditor, ManagedDesktop, NetWeb, VisualStudioExtension and Microsoft.VisualStudio.Component.VSSDK in installer state |
| Desktop tools | MSBuild\Current\Bin\MSBuild.exe 18.13.2.60702, VSCT, CreateExpInstance, VSIXInstaller and VSIX build targets |
| .NET | SDKs 10.0.405 and 11.0.101. dotnet nuget reported 8.0.1-rc.57104. Self-contained server uses Microsoft.NETCore.App 10.0.16 |
| Framework references | v4.0, v4.5 through v4.5.2, v4.6 through v4.6.2, v4.7.1, v4.7.2, v4.8 and v4.X in the reference directory |
| Project pins | Microsoft.VisualStudio.SDK 17.14.40265, Microsoft.VSSDK.BuildTools 17.14.2094. Adapter compiles against Newtonsoft.Json 13.0.4 with host runtime binding. Tests use Microsoft.NET.Test.Sdk 17.14.1, xUnit 2.9.3 and runner 3.1.4 |

The net472 host choice is supported by actual compilation and execution on this build. Consumer profiles remain independent. No Visual Studio workload or SDK was installed. The installed .NET 11 CLI reported creating its ASP.NET Core development certificate on first use during the NuGet version check. No certificate trust command ran. Only the authorized ApiEmmet13B development hive was deployed to. No hive was reset.

## Feasibility evidence

| Experiment | Observed result |
| --- | --- |
| A · shell | Initial pkgdef lacked an assembly path and the activity log showed a UI library load failure. Setting UseCodebase in MSBuild supplied the package-relative path. DTE then resolved Tools.RunEmmetProbe, invoked the command and recorded the marker. The production package loaded on Backend Status. Status and Show Output left the child count at zero. Visual layout remains manual. |
| B · MEF | The C# broker's explicit invocation returned the exported synthetic item and description. Native commit, automatic colon trigger, competing providers, Tab, Enter and Escape remain unverified. Keep explicit command support and defer production completion. |
| C · editor | DTE placed the caret in a synthetic document. The delayed command changed only api:demo to a fixed block comment, preserving the prefix. One Undo restored the original. Moving the caret, changing text or selecting text canceled pending edits. Switching and closing left the other document unchanged. A separate newly created unsaved C# document (temporary backing path, Saved false) also expanded and reverted with one Undo. No filename-based retargeting. |
| D · backend | The managed harness replayed 16 v1 exchanges against the staged server, including local Courier load, discovery, DTO output, provider/media options, structured errors and shutdown. The shell negotiated local-only v1. No production load action is exposed. |
| E · ownership | Automated denial logged Activation denied with no child. Approval reached Ready. Restart changed PID 22484 to 19956 and solution close stopped it. Two hosts owned 6388 and 5268 separately, with independent shutdown. Forced exit of disposable host 21636 stopped child 8352. Separate headless owners confirmed catalog isolation. |

Host observations used PID-specific DTE automation, shell activity records, process observation and scoped UI automation for the synthetic consent dialog. The first dialog runner looked for a window named API Emmet, whereas the shell used Microsoft Visual Studio. A later strictly scoped test confirmed both choices. The normal and forced checks used only synthetic documents and solutions. Visual inspection and actual keystrokes are recorded separately in the [checklist](visual-studio-manual-test-checklist.md).

## Production foundation

- [ApiEmmetPackage](../extensions/visualstudio/src/ApiEmmet.VisualStudio/ApiEmmetPackage.cs) uses AsyncPackage, VSCT and solution events. Commands are Enable API Emmet for Current Solution, Backend Status, Restart Backend and Show Output. The Output pane retains up to 200 event lines before clearing. Successful writes also record fixed summaries in ActivityLog. Raw child stderr is drained and discarded.
- [Session](../extensions/visualstudio/src/ApiEmmet.VisualStudio/Backend/Session.cs) moves from Disabled to Authorized, Starting and Ready. A fault requires explicit restart. Revocation advances the epoch, cancels startup and detaches the owner. Shutdown runs asynchronously and replacement waits for cleanup. Disposal is terminal. Only session startup is grantable. No solution settings, secrets or persistent grants are consumed.
- [Installation](../extensions/visualstudio/src/ApiEmmet.VisualStudio/Backend/Installation.cs) verifies a fixed installed-relative backend tree against embedded SHA-256 values, rejects additional files, traversal and reparse points, and requires both manifests. The adapter, hash inventory and installation directory must themselves be trusted. No development or solution override exists.
- [OwnedProcess](../extensions/visualstudio/src/ApiEmmet.VisualStudio/Backend/OwnedProcess.cs) uses private pipes, a restricted environment, a Windows job with kill-on-close, an explicit child handle list and atomic job assignment. Failure prevents launch. Retaining the native process handle fixed exit-code retrieval for a process created outside Process.Start. The [managed client](visual-studio-rpc-client.md) validates the handshake, correlates requests and fails pending calls on disconnect.
- A separate classic VSIX project and linked-source Framework tests preserve the optional build boundary. Backend DLLs are VSIX payload items, never assembly references. Initial Content and None staging caused Framework versus .NET 10 binding conflicts. Moving these to VSIXSourceItem and post-build copy fixed the conflict. The test runner disables shadow copying to reproduce installed-relative lookup.

## Final regression and packaging

| Gate | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| Existing .NET solution | 168 | 0 | 0 |
| VS Code Node tests including approved public HTTPS and shared fixtures | 27 | 0 | 0 |
| New Windows net472 foundation tests | 25 | 0 | 0 |
| Total | 220 | 0 | 0 |

The foundation suite covers frame corruption, oversize rejection, typed IDs, late cancellation, timeouts, error redaction, termination, authorization, stale startup, hashes, directory junctions and recovery. Existing solution build reported zero errors and warnings. TypeScript build and ESLint passed. No production Core, CLI, server, VS Code, template, profile, root solution or workflow change. No performance benchmark rerun. Non-Windows execution was not tested.

Both VSIX projects compiled. The probe build finished cleanly after using ItemList. The production compilation reported three VSTHRD003 diagnostics on cross-context task waits or returns in Session and RpcClient. These tasks originate on the thread pool or asynchronous stream completion and no shell caller synchronously waits for them. Keep this invariant and review before introducing UI callbacks. No warning was suppressed.

The [archive verifier](../extensions/visualstudio/packaging/verify.ps1) checked registration, architecture, allowlist, sensitive markers, staged hashes, runtime, template inventory and third-party notices. The development output is artifacts/visualstudio/ApiEmmet.VisualStudio-dev-win-x64.vsix, 300 entries, 88,163,604 bytes, SHA-256 48B230CEAFCBE4A898C4C3E2C47EA7A5BD0A1793A696F7DCC5011624E9855AB1. The internal manifest reuses the repository's api-emmet publisher string. No public identity or licensing decision was made. Experimental deployment used MSBuild. A clean-machine VSIXInstaller run is still outstanding.

## Handoff

Use [build steps](../extensions/visualstudio/README.md) and the [experimental runbook](visual-studio-manual-test-checklist.md). Local evidence includes ignored artifacts/foundation-host.xml, containment.xml, broker.xml, HostTest-pair.xml, OtherHost-pair.xml and regression logs.

Next add separate local path consent and alias management. Check session epoch on every result, retire uncertain catalog mutations and test real solution closure during load before enabling them. A universal shell trust callback remains unverified. Keep the explicit gate and never infer other permissions. Mutable installation races, debugger shutdown and normal active-session IDE exit warrant additional testing. No public distribution, other IDE builds, editions or ARM64 claims. See [progress](visual-studio-foundation-progress.md).
