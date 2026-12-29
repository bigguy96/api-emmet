# Advanced customization validation matrix

2026-12-29 · Windows x64 · Visual Studio Community 2026 18.13.2 · ApiEmmet13B. All live checks were automated with DTE, UI Automation or the disposable broker driver. Nothing here represents physical keyboard or clean-machine sign-off.

## Final suites

| Suite | 13B.3B passed | 13B.3C passed | Failed | Skipped |
| --- | ---: | ---: | ---: | ---: |
| Shared solution, Core, CLI, contracts and RPC | 168 | 168 | 0 | 0 |
| VS Code | 26 | 27 | 0 | 0 |
| Visual Studio adapter | 89 | 97 | 0 | 0 |
| Total | 283 | 292 | 0 | 0 |

The previous HTTPS skip ran with isolated client trust. TypeScript, ESLint, solution build, desktop MSBuild and archive verification passed. No final compiler warnings or errors. The previous 24 independent compilations and six runtime checks are historical. They are not counted again.

## Live scenarios

| Prompt items | Observation | Extent |
| --- | --- | --- |
| 1–3 | Scoped enable, local Smart, Courier and Archive loads, built-in descriptors | 0.5.0 installed-relative backend path observed. Fixed a missing empty parameter object for template/packs and retested. |
| 4–6 | Load without validation denied. Explicit authorization displayed Host proof metadata. Separate load succeeded. | Host and adapter. Changing a pack does not authorize reading a different root. |
| 7–12 | Edited Dto/client.sbn. Old content refused. Revalidation loaded changed source. Custom comment appeared in preview and ApiClient.cs. Legacy profile rejected the modern pack. Unload restored built-ins. | Earlier feature build. Final host also loaded a custom root and exercised built-in batch generation. |
| 13–14 | Preview listed 13 starter files and creation produced 13. Separate Manage command was required. | Host and adapter. Grant absence explicitly asserted in the adapter. |
| 15–18 | Declined then accepted HTTPS transport activation. HTTP URL refused. Normalized destination prompt and generic HTTPS failure observed against an untrusted local development endpoint. | The host automation did not reliably capture the final URL confirmation sequence. Successful TLS, independent certificate rejection, redirect refusal and remote generation verified with the real RPC implementation under test-only trust. No positive trusted HTTPS host claim. |
| 19–21 | Selected DispatchRecord and CargoAddress using Add / remove. Generated selected and all, each with two source choices. | Live and automated. Dependency handling through single and combined generation remains covered by the adapter suite. Separate endpoint dependency command was not repeated live. |
| 22–28 | Created ApiClient.cs and Widget.cs under the synthetic SDK project. A second review showed conflicts. Custom source marker observed. | Live. Exact content checks for every compiled file, traversal, immutable snapshots and preservation after external creation were automated outside VS. |
| 29–30 | Controlled cancellation between files and another creator winning a later path preserved previous files and reported unattempted output. | OutputTests, no live disk-full simulation. |
| 31–32 | Initial DTE switch with modal review wrote two files into the disposable folder. Added an independent shell document-path check. Rebuilt, then repeated the switch with empty and nonempty selections. Both wrote zero. The latter reported both files unattempted. Unchanged control wrote two. | Live safety regression fixed. No existing files overwritten. |
| 33–34 | DTE FindProjectItem returned both newly created DTOs. | Project item presence does not establish Compile membership. Default and customized rules require inspection. Traditional, linked and shared cases use manual fallback. No project edits. |
| 35–37 | Active custom pack, exact csharp-service commit, progressive segments, 11 automatic triggers, Roslyn WriteLine and active signature help. Reload, unload and restart refused stale commits. | Live broker. Authentication and upload combinations compiled on both targets. No additional live transfer execution. |
| 38–40 | Restart replaced the child, browse unavailable. Closing the solution disabled restart and left zero backend children. Host exited. | Live, original experimental probe restored after testing. |

The first feature deployment contained the changed DLL under incremental 0.4.0 metadata. A full rebuild deployed 0.5.0 before the final stale, built-in descriptor, native and HTTPS checks. Use a clean rebuild after manifest changes. Only the experimental hive was used.

## Automated safety and integration

- [PackTests](../extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests/PackTests.cs) checks denial, built-ins, traversal, cyclic includes, syntax, disallowed commands and environment access, file limit, activation, stale edits, reload and unload. Existing [ProfileTests](../tests/ApiEmmet.UnitTests/ProfileTests.cs) cover reserved and duplicate IDs, unsupported metadata, deep or amplified output, data-only rendering and cancellation. No formal sandbox guarantee.
- [RemoteTests](../extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests/RemoteTests.cs) uses a second untrusted listener, redirect to HTTP, oversized and malformed data, confirmed URL matching, reload failure retention, revocation and normal restart. Shared RPC checks exercise timeout, cancellation, invalid requests and redaction. No DNS rebinding experiment, compression stress or proxy credential handling. No authenticated retrieval.
- [BatchTests](../extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests/BatchTests.cs) covers two profiles, selected dependencies, all, recursion, partial schemas, duplicate requests, count limit and cancellation. File conflicts block writes. The additive contract assertion uses Document and a dictionary mapping, which needs no standalone file.
- [OutputTests](../extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests/OutputTests.cs) exercised an actual Windows junction using API_EMMET_TEST_JUNCTION. Other cases include traversal, unsupported extensions, devices, streams, path length, case collisions, altered input, missing confirmation, consumed approvals, changed root and revision, concurrency, partial completion and cancellation. Access denial and I/O errors were injected at revalidation. Real disk exhaustion, mid-write device failure and hostile filesystem races remain unverified.
- [AdvancedTests](../extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests/AdvancedTests.cs) exercises scaffold creation, descriptor validation, explicit activation and reviewed byte-equivalent output. The [consumer script](../extensions/visualstudio/tests/verify-consumers.ps1) with -Advanced compiled ten isolated projects without API Emmet references. Each target covered built-in Generate All, combined service and DTOs from an authorized loopback source, custom selected DTOs, custom key plus bearer and custom multipart generation. The synthetic custom pack adds source markers. No arbitrary user templates were compiled.
- net10.0 used C# 14, System.Text.Json and platform references. net472 used C# 7.3, System.Net.Http, Newtonsoft.Json 13.0.4 and build-only reference assemblies 1.0.3. All ten compiled with zero warnings and errors. Runtime evidence concerns TLS retrieval, RPC, file creation and host behavior. These new generated consumers were not executed.

## Failures during development

Corrected two assumptions about the selected dictionary schema, a redundant close of an already disposed test pipe, a nullable test warning, a PowerShell script syntax error, missing built-in RPC parameters and stale incremental manifest metadata. A measurement collided with another output test. The single-writer guard correctly refused it. Grouped writer tests in one collection and retained an explicit concurrent refusal test. Corrected the live stale document defect above. After remediation the affected 12 targeted checks and final complete suites passed. The HTTPS UI driver limitation remains disclosed.

See [manual checks](visual-studio-manual-test-checklist.md), [timings](visual-studio-advanced-customization-performance.md) and [reproduction](visual-studio-testing-strategy.md).
