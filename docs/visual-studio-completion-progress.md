# Prompt 13B.3A · completion progress

Baseline 522bf26 on feature/visual-studio-integration, clean. Reuse the MVP report, live workflow and existing staged server.

## A · Editor gate in progress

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
