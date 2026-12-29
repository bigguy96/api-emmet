# 0.5.0 performance and reliability

Windows x64, VS Community 2026 18.13.2, Framework 4.7.2 Debug adapter and self-contained Release .NET 10 server. Times are wall-clock milliseconds. Median averages the middle pair for even counts. P95 uses nearest rank, equal to maximum for these small samples. The targeted run precedes full regression.

| Operation | n | Median | P95 | Max |
| --- | ---: | ---: | ---: | ---: |
| Validate custom pack | 6 | 35.15 | 59.76 | 59.76 |
| Activate reviewed grant | 6 | 6.15 | 8.17 | 8.17 |
| Validate and reload | 6 | 41.01 | 95.44 | 95.44 |
| Operator suggestion query with active pack | 6 | 1.47 | 77.52 | 77.52 |
| Courier schema listing | 6 | 0.53 | 13.57 | 13.57 |
| Larger schema listing | 6 | 0.95 | 2.11 | 2.11 |
| Courier batch and preview model | 6 | 29.31 | 157.85 | 157.85 |
| Larger batch and preview model | 6 | 53.08 | 62.02 | 62.02 |
| Courier destination plan | 6 | 0.79 | 12.35 | 12.35 |
| Larger destination plan | 6 | 6.35 | 9.06 | 9.06 |
| Courier create-new | 6 | 16.94 | 22.62 | 22.62 |
| Larger create-new | 6 | 424.07 | 479.64 | 479.64 |
| Loopback HTTPS load and parsing | 6 | 5.02 | 266.60 | 266.60 |
| Host automatic colon completion | 11 | 63 | 66 | 66 |

[AdvancedTests](../extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests/AdvancedTests.cs) uses Courier with two schemas and a derived document with 80 additional object schemas. Tests include server initialization outside the repeated batch measurements. They time re-reading and hashing a scaffolded pack, server rendering, preview model creation, planning and byte output. File checks use a synthetic constant project callback. They exclude IDE project lookups and WPF painting. The first batch includes cold renderer work. File creation scales with per-file revalidation and exclusive open. No check was removed to improve the timings.

[RemoteTests](../extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests/RemoteTests.cs) measured one HTTPS load and five authorized reloads with the test server. Sorted samples were 2.13, 2.70, 3.39, 6.65, 10.94 and 266.60. The measurement includes TLS, HTTP, parsing, publication and RPC. It does not isolate parser CPU or model WAN performance. Cancellation was checked functionally at file boundaries and in stalled RPC tests. No reliable physical cancellation latency was measured.

With Host proof active, 11 VSStd2K colon commands to native ItemsUpdated took 62, 62, 65, 63, 63, 65, 66, 65, 62, 61 and 66. The prior 0.4.0 median was 48 and P95 74. The earlier 0.3.0 median was 64 and P95 89. The 15 ms median change warrants tracking. The tail did not worsen, and operation lookup does not read templates or fetch URLs. The template segment itself took 181 ms on one invocation. No statistically controlled attribution is possible.

Three simultaneous fresh owned backends reached ready in approximately 1.29 s each in the isolated timing run. A previous overlapping test measured 1.45, 1.45 and 2.54 s. Both stayed below the unchanged ten-second startup limit. This does not rule out the five prior timeouts under heavier contention. The prior two-thread test runner cap remains. Output tests share a collection because independent concurrent test writers hit the expected single-writer refusal. Retain real concurrent startup and writer contention tests for 13C.
