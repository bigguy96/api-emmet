# Visual Studio autocomplete and Emmet experience · Prompt 13B.3A

**CONDITIONAL GO for independent Prompt 13B.3B generation features.** Keep generation behind the explicit preview command. Native segment selection works on the tested Visual Studio installation. No global keyboard handler, direct insertion preference or Tab-to-code path was introduced. Physical keyboard and full snippet validation are still open.

## Scope and environment

Implementation began at 522bf26. Work resumed on a clean feature/visual-studio-integration branch at 7a33bdf with the earlier gate, provider and tests already present. This report preserves the [MVP evidence](visual-studio-mvp-report.md). The tested host was Visual Studio Community 2026 18.13.2, build 18.13.12514.329, x64, experimental suffix ApiEmmet13B. The package uses classic VSSDK 17.14 and .NET Framework 4.7.2 with the existing self-contained .NET 10 server. No primary installation, system change, new server, protocol change or publication was required.

## Results

- The mandatory live editor gate passed in an actual Gate.csproj and an untitled C# document. Saved and unsaved buffers, two views, read-only spans, virtual space, projection buffers and multiple selections were exercised. Holding real generation results across editor changes, closure and restart demonstrated stale rejection. Switching solutions revoked consent. Exact undo restored every character in the tested successful replacements.
- The [architecture](visual-studio-completion-architecture.md) uses one session, the native async source and a provider-specific commit guard. Suggestions cover aliases, methods, schema names, operations, routes, built-in templates, model and combined suffixes. Explicit invocation defaults on. Automatic suggestions default off. The native broker controls filtering and item selection.
- Six initial broker commits preserved surrounding text. Follow-up tests confirmed typed colons, partial segments, DTO selection and routes. Roslyn supplied ordinary identifiers, methods, members and keywords. The editor indented normally through its Tab command. Explicit signature help and the snippet picker opened. See the [matrix](visual-studio-completion-validation-matrix.md) for exact evidence and limits.
- Generation requires the user's explicit command and review. A synchronous native commit cannot safely wait for generation. A selected method can still need authentication decisions, media choices or companion files. Bind Tools.ExpandAbbreviation to a preferred shortcut. Earlier native commits and the later reviewed replacement have separate undo boundaries.
- Supersession, focus loss, dismissal, catalog changes and owner shutdown invalidate work. A new sequence guard avoids retaining the last snapshot in the provider after a query starts. The final host refused stale commits after reload, unload and restart and suppressed late results after edits and document switches. Both normal exit checks found no remaining owned child.
- The resumed validation identified an ambiguity gap for operations returned by qualified suggestions when typing an unqualified prefix. The adapter now validates those selectors against the backend before offering them across aliases. It also normalizes Unicode line separators in descriptions. No credentials, remote access, external references, new template roots, clipboard reads or automatic generated-file writes were added to completion.

## Build, tests and measurements

The solution and desktop extension builds completed without diagnostics. The final adapter test build and TypeScript/ESLint run also emitted no warnings or errors. **270 tests passed, zero failed and zero skipped** across 168 .NET solution, 27 VS Code and 75 Visual Studio tests. Shared protocol tests are included in those totals.

During targeted development ten assertions compared a direction marker using a culture-sensitive string search. Ordinal comparison fixed the false matches. A stalled peer could also deliver its fake initialization frame before the client registered the ID. The peer now waits for registration. All nine controlled invalidation cases passed after correction. No production timeout was lengthened. The host driver's preparation script also built successfully in a separate ignored scratch directory.

CompletionWorkflowTests assembled supported abbreviations from actual suggestions, compared every generated filename and code string against explicit generation, then exported synthetic evidence under the ignored test output. The independent verifier built six projects without extension or application references. It used net10.0 with C# 14 and System.Text.Json, or net472 with C# 7.3, Framework reference assemblies and Newtonsoft.Json 13.0.4. All compiled with zero warnings and errors. The checked cases were GET and POST with their companion models and a named DTO with dependencies. These are compilation results, separate from the prior MVP loopback runtime evidence.

The final warm native operation list had a 64 ms median and 89 ms P95 over 11 samples. The 1,002-operation adapter query had an 8.071 ms median and 24.886 ms P95. Cold paths and the first preview were significantly slower. The [measurement report](visual-studio-completion-performance.md) records outliers and sample sizes. No completion cache was justified.

## Internal archive

| Field | Verified result |
| --- | --- |
| VSIX | artifacts/visualstudio/ApiEmmet.VisualStudio-completion-win-x64.vsix |
| Version and platform | 0.3.0 · amd64 · Community [18.0,) |
| Entries | 300 |
| Bytes | 88,255,547 |
| SHA-256 | D890CF905449857C8F44E83686BB73AC6D3817AC08AB9162D8ECD0DB160F36B1 |

The verifier checked MEF, options, menus, package registration, target, self-contained runtime, both template sets, notices, stage hashes, path restrictions and sensitive patterns. Test drivers are separate from the production project. Backend discovery uses the installed assembly location. The inventory and Windows job constrain loading and cleanup, while same-user tampering between verification and execution remains a risk. The hive is not a security sandbox. This unsigned internal build has no clean-machine or uninstall certification.

## Remaining decisions

Continue with generation features that preserve explicit review. Keep automatic triggering opt-in. Complete the [keyboard checklist](visual-studio-manual-test-checklist.md) across keymaps and competing extensions before broad enablement. Investigate cold latency and automatic parameter help separately. Direct and Tab generation would require an independently validated gesture and asynchronous edit lifecycle. Distribution work remains with 13C.
