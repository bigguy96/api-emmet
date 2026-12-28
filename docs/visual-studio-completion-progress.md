# Prompt 13B.3A · completion progress

Baseline 522bf26 on feature/visual-studio-integration, clean. Reuse the MVP report, live workflow and existing staged server.

## A · Editor gate passed

Use an isolated synthetic C# project and test-only EmmetProbe build in ApiEmmet13B. Hold results after production generation before attempting the original insertion. B–F pending. No completion-driven edits before live validation.

Gate work added tests/Host/Gate.cs in an isolated EmmetProbe variant. First live run confirmed production preview, selected insertion and exact Undo. Project count included miscellaneous items, so the harness now checks the project item owner directly using the SDK-generated solution. A busy-shell DTE invocation was rejected during project startup. Retrying after load. No production edits yet.

A passed in Visual Studio 2026. The second launch verified project membership in Gate.csproj. After generation the test driver changed caret, selection, buffer, active document, closed a document and restarted the backend. All stale insertions were rejected. Real read-only regions, virtual space, multiple selections, a projection and a second view were exercised. Project and unsaved untitled C# edits preserved neighbors and exact Undo. Switching solutions revoked the grant and rejected the held result. No host remained open.

## B · Native suggestion source

Inspected 17.14.249 SDK metadata and the MEF experiment. InitializeCompletion runs on the UI thread and GetCompletionContextAsync once per session off thread. Use the package catalog, bounded queries and no cache. C–F pending.

B model passed 25 targeted tests. The installed Roslyn compiler assemblies referenced newer immutable and metadata assemblies than the VSSDK. Use the same compile-only Roslyn NuGet version as the linked tests. The host supplies runtime assemblies.

B production provider and classic options registration added. The shell and MEF share a passive accessor. The managed reader allows abbreviation/suggest and server-side validation. Roslyn checks run after a 45 ms debounce on bounded snapshots.

## C · Native insertion and coexistence

Keep generated code out of completion. Guard only items tagged by this source. Verify actual broker participation. D–F pending.

C added CompletionSource.cs, a MEF registration in the 0.3.0 manifest and verification of settings plus the component. A separate Native.cs host driver uses broker item events and editor command routing. Initial build and archive verification passed.

## D · Gesture decision

Use native segment commits and the assignable Tools.ExpandAbbreviation for generation. The synchronous commit interface is unsuitable for asynchronously generating unreviewed output. No direct or Tab generation. Preserve the existing preview and single Undo.

## E · Targeted validation and timings

Run representative pairing, malicious metadata, cancellation and measured calls. F host checks underway in parallel.

Resumed at 7a33bdf on feature/visual-studio-integration with a clean tree. Reused the first native run. Six segment commits preserved exact text. The native broker returned API Emmet items on two simulated colon commands and Roslyn supplied public. A member test put System.Console. directly in a class body and did not find WriteLine. Retest in a method. Dismissal and indentation succeeded. CompletionWorkflowTests passed both cases, including repeated small and 1,002-operation measurements. Six independent .NET 10 and Framework 4.7.2 consumers compiled with zero warnings or errors. Explicit preview timings were 748, 188, 134, 139 and 210 ms.

## F · Host acceptance and release checks

E completed. Added server validation for ambiguous unqualified candidates, Unicode separator handling, a real malicious summary test and controlled suggestion cancellation. Corrected ten culture-sensitive assertions using ordinal comparison. A stalled test peer could respond before request registration. Added a handshake barrier and all nine pending-request cases passed. Final suite counts include these fixes.

F completed. The final provider releases its pending snapshot on query start and invalidates work on focus loss. Tests/Host/Native.cs exercised typed colons, partial segment commits, method-context Roslyn items, dismissal, switching, buffer changes and stale commits after reload, unload and restart. The native command timings gave a 64 ms median and 89 ms P95. Explicit signature help and the snippet picker opened. Automatic signature timing and physical key behavior remain manual. Normal shutdown released the owned backend. The original experimental probe was restored and hash checked.

Final status is CONDITIONAL GO for independent 13B.3B generation work. A–F are complete. The solution, VS Code and Visual Studio suites passed 168, 27 and 75 tests respectively with zero failures or skips. The verified internal 0.3.0 completion VSIX is unsigned and contains 300 entries. See the [report](visual-studio-completion-report.md), [architecture](visual-studio-completion-architecture.md), [performance](visual-studio-completion-performance.md), [matrix](visual-studio-completion-validation-matrix.md) and [manual follow-up](visual-studio-manual-test-checklist.md). No new commits or pushes.
