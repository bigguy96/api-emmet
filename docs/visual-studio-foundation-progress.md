# Prompt 13B.1 foundation progress

## A · Environment and probe

Starting tree clean at a81f7bb on feature/visual-studio-integration. Reviewed the 13A design, ADRs, 16 exchanges and separate cancellation case. Root solution stays independent. Visual Studio Community 2026 18.13.2, VSSDK, desktop MSBuild and net472 reference assemblies detected. No SDK installation needed. Experimental authorization requested. Pending B shell, C transport, D ownership, E package and regression.

Probe restored 17.14.40265 and BuildTools 17.14.2094. Classic net472 build and VSCT succeeded. Deployment authorized for ApiEmmet13B only. Initial shell log showed a missing assembly path. Testing explicit CodeBase registration.

The MSBuild UseCodebase property generated the required package-relative path. Probe builds cleanly. Staged the existing self-contained server with both packs and third-party notices. Host command verification continues.

## B · Package and shell

Separate classic VSIX and net472 linked-source test project under extensions/visualstudio. Root solution unchanged.

The new ApiEmmet13B hive loaded the corrected probe and invoked Tools.RunEmmetProbe. DTE confirmed // api:demo became // /* EmmetProbe */ and one Undo restored it. Output read through DTE unavailable. Status and Show Output are passive. Enable prompts with default No. Production shell build follows dependency implementation.

## C · Managed v1 transport

Using bounded frames and Newtonsoft.Json with no polymorphic type handling. Replay the shared contract with an independent client.

14/14 initial net472 transport tests passed. Shared replay will use the independently staged executable.

## D · Authorization, ownership and session

Installed-relative hash inventory and atomic Windows job association implemented. No fallback to uncontained startup. Testing real process and session lifecycle.

Staging initially polluted Framework references with .NET 10 files. Switched to VSIXSourceItem and post-build test copy. Disabled test shadow copying for installed-relative discovery. Retained native process handle for exit checks. 22/22 targeted tests passed including live fixture replay. ApiEmmet13B loaded the production package, reported Disabled, Authorized and Ready. Restart replaced PID 22484 with 19956. Solution close revoked and stopped the child. Dialog driver did not establish denial.

## E · Verification and handoff

Initial VSIX 300 entries. Checking host failure, editor guards, regression and final archive.

## Final checkpoint · A–E complete

- A verified Windows Community 18.13.2, VSSDK, classic net472 load, exported completion and description through the C# broker, delayed edits and one Undo. EmmetProbe lives under extensions/visualstudio/experiments only. Corrected the missing CodeBase and obsolete completion collection.
- B registered the four production shell commands. Passive status leaves the backend stopped. Experimental deployment used the authorized ApiEmmet13B suffix. No primary installation change.
- C added the bounded managed v1 client, shared fixture replay and transport failures under extensions/visualstudio/tests. The protocol and existing clients are unchanged.
- D verified explicit No then Yes, independent sessions, restart, solution close, unexpected peer exit, job containment after forced test host exit, manifest checks and junction rejection. The initial dialog locator mismatch was resolved using exact synthetic solution text and PID.
- E built and verified the [development artifact](visual-studio-foundation-report.md#final-regression-and-packaging). Existing solution 168/168, VS Code 27/27, foundation 25/25. Production build has three VSTHRD003 warnings under review. CLI first run reported creation of an ASP.NET development certificate without a trust operation.

Changed files include the new extensions/visualstudio subtree, [report](visual-studio-foundation-report.md), [RPC guide](visual-studio-rpc-client.md), [manual checklist](visual-studio-manual-test-checklist.md), this tracker, README, CHANGELOG, ADR 003, technical debt and the architecture, development, lifecycle, security, packaging, feasibility and implementation guides.

**CONDITIONAL GO for 13B.2.** No unresolved host load, wire integrity or ownership failure observed. Keep all file, template and remote permissions disabled pending separate review. New unsaved C# document expansion and Undo also passed. Manual IDE presentation and native keyboard checks remain. Test stale catalog mutations and trust changes before enabling local loads. No release action authorized.
