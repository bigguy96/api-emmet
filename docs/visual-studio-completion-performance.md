# Completion performance · Visual Studio 2026

2026-12-28. Windows x64, eight logical processors, VS Community 2026 18.13.2, Framework 4.7.2 adapter, local self-contained win-x64 .NET 10 backend. Debug builds. Milliseconds below use the median of the middle pair for even counts and nearest-rank P95. The measurements are observations on one development machine.

## Host

| Operation | n | Median | P95 | Max |
| --- | ---: | ---: | ---: | ---: |
| Warm automatic operation list, final build | 11 | 64 | 89 | 89 |
| Explicit method preview, first and subsequent opens | 5 | 188 | 748 | 748 |
| Same preview, subsequent opens only | 4 | 163.5 | 210 | 210 |

The test-only driver routed a colon through VSStd2K TYPECHAR after api:dispatch:get and measured to the first ItemsUpdated containing fetch_dispatch from the production source. Raw final samples were 89, 62, 64, 65, 60, 64, 62, 64, 64, 63 and 63. The native list included the debounce. This measures discovery by the editor, not pixels painted or physical key latency. The first unqualified request in that launch took 775 ms. In an earlier launch the first alias request took 676 ms. These were different cold paths.

Preview timing used UI Automation from invoking Preview until HttpClient text was available. Samples were 748, 188, 134, 139 and 210. These include polling. The small sets make P95 equal to the maximum. There is no completion-to-generated-code or direct insertion path to time.

## Adapter and backend

[CompletionWorkflowTests](../extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests/CompletionWorkflowTests.cs) uses Courier (1,835 bytes, 2 operations) and a derived 1,002-operation document (1,067,480 bytes). The schema set stays small. Each input uses four new initialized backends, each with one initial query and five iterations of the other cases. These numbers include local adapter work, transport and server processing when applicable. They exclude the IDE, syntax scan and debounce. No separate server CPU or pipe-only timings were collected.

| Query | n per input | Small median | P95 | Max | Large median | P95 | Max |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Initial api: | 4 | 133.910 | 1175.129 | 1175.129 | 109.542 | 140.764 | 140.764 |
| Alias prefix | 20 | 0.024 | 0.042 | 0.104 | 0.023 | 0.059 | 0.073 |
| Methods | 20 | 7.793 | 26.103 | 31.745 | 11.224 | 30.384 | 54.005 |
| GET suggestions | 20 | 1.544 | 18.401 | 24.429 | 8.071 | 24.886 | 27.796 |
| Filtered operation | 20 | 1.558 | 2.361 | 2.561 | 5.778 | 22.372 | 29.748 |
| Schemas | 20 | 0.826 | 2.114 | 4.265 | 0.984 | 1.275 | 1.372 |
| Templates | 20 | 5.299 | 96.705 | 107.317 | 6.242 | 95.934 | 126.816 |
| Explicit generation | 20 | 9.662 | 556.712 | 577.880 | 13.061 | 548.437 | 560.702 |
| Cancel to task settlement | 20 | 0.252 | 2.826 | 17.624 | 0.292 | 0.568 | 0.715 |
| Rapid sequence | 20 | 3.459 | 13.912 | 15.009 | 12.631 | 40.401 | 49.341 |

The rapid case supersedes four queries and awaits the fifth. Cancellation measures local settlement, including a race where the peer can finish first. Separate stalled-transport tests verify deterministic cancellation. The alias prefix matches no verb and needs no RPC. The other cases include first use of each method per backend, explaining why they are not uniformly warm.

## Interpretation

The measured warm host case meets the proposed 100 ms median and 200 ms P95 targets. No claim extends to every catalog, cold start or renderer. The initial small-input outlier occurred in the full run alongside other regression activity. The earlier targeted run had a 109.018 ms median and 137.836 ms maximum for the same initial case. The larger fixture did not exhibit a matching slowdown. The first request fans out into bounded verb checks. The evidence does not isolate the cause. Profile cold startup and generation separately before optimizing. No cache was added. A cache would not address the first request and would add invalidation risks for grants and settings.
