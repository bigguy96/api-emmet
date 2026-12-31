# Host performance · 13C.2

## Visual Studio Community 2026 18.13.2

Windows 11 Pro x64, i5-1135G7, eight logical CPUs, approximately 16 GB RAM. Debug VSIX, bundled x64 server. A separate sustained-session process and runner were active. Solution loading, Roslyn warm-up, disposable host startups, test compilation and Code runs competed during parts of validation. No CPU isolation. Values in milliseconds, middle-pair median and nearest-rank P95. A single observation has no useful percentile estimate.

| Operation | n | Median | P95 | Max |
|---|---:|---:|---:|---:|
| Original hardened build, warm explicit operation | 11 | 64 | 138 | 138 |
| Original hardened build, warm automatic operation | 11 | 64 | 264 | 264 |
| ADC54F33 with starter pack, warm explicit operation | 11 | 63 | 68 | 68 |
| ADC54F33 with starter pack, warm automatic operation | 31 | 63 | 74 | 83 |
| Mixed solution, Preview to readable source | 14 | 155 | 298 | 298 |
| Two DTOs, Review folder to plan text | 5 | 117 | 130 | 130 |
| Two DTOs, Authorize and create to result text | 5 | 112 | 128 | 128 |
| First backend start per experimental IDE | 7 | 869 | 4961 | 4961 |
| Completed restart, backend Starting to Ready | 5 | 391 | 485 | 485 |

**Native boundary.** [Driver](../extensions/visualstudio/tests/Host/Native.cs) starts a stopwatch immediately before explicit broker invocation or routing a colon through VSStd2K TYPECHAR after `api:dispatch:get`. It stops on the first ItemsUpdated containing fetch_dispatch. Includes debounce. Excludes painting, physical input and source generation. First explicit after authorization and catalog load was 1,255 ms on the initial host and 561 ms on the final host. The latter also observed alias 71, method 57, schema 76, partial operation 61, custom service template 76, combined mode 62 and route 62, one sample each.

The prior 63/66 ms warm automatic reference and [earlier completion study](visual-studio-completion-performance.md) predate this run. First automatic series had one 264 ms observation among ten at 56–75 ms. It crossed the 200 ms P95 investigation threshold. Repeated on the rebuilt host with a larger sample and a validated custom pack. Median matched the reference and P95 was 8 ms higher, within the 100/200 ms targets. No single cause isolated. Pack state, host warm-up and workload differed. No cancellation or security settings relaxed.

Final automatic samples in order, ms

```text
74 62 63 61 67 63 61 68 74 59 62 64 83 60 65 62
69 55 66 67 63 57 63 68 59 48 66 62 63 64 65
```

**UI Automation.** Times include polling and UI Automation traversal. Endpoint filter to matching list item 473 ms including debounce. Generate selected to detected profile 101 ms, Generate dependencies to detected profile 79 ms and dependency preview to metadata 116 ms. These are combined configuration and framework-read times. The 14 source readings cover three project variants and eleven modern operations, with first-use costs included. The incomplete OR choice is a validation case and excluded. Five plan and creation samples used fresh directories and the same two schemas. An initial attempt to read the static metadata label as an edit control failed in the timing harness. Only successful value-field measurements are tabulated.

**Lifecycle.** Activity log Starting to Ready excludes approval and IDE launch, includes process startup and negotiation. Fresh launches span the initial, interim and final builds. One additional reopen took 412 ms. A controlled crash to explicit restart measured 690 ms from invoking Restart until loading was available. A second IDE launched while the first remained active. Its startup through authorization and observation took 23,415 ms including scripted waits and deliberate denial. Its backend alone took 425 ms. This is not synchronized dual-launch latency. Rapid typing, cancellation and stale commit were behavioral checks without individual latency samples. No isolated project-reader timing or physical key latency was measured.

## Sustained single-process observation

[ReleaseSoakTests](../extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests/ReleaseSoakTests.cs) ran in a separate Windows net472 test runner with the staged backend. Five-second smoke passed. The extended run reached 1,800,059 ms, one process identity throughout, 2,222 complete rounds and 8,888 groups. One authorized custom pack remained active. Each round loaded Courier and Smart, performed four groups and unloaded both. Each group searched endpoints and schemas, canceled eight suggestions, required a successful suggestion, generated a combined client and DTOs, generated a DTO batch and reloaded Courier. Cancellation could race normal completion. No claim that every cancellation won.

Each of the 2,222 samples had two aliases before unload, zero after, zero pending RPCs after unload. These are boundary samples, not peak in-flight counts. First, median, nearest-rank P95, maximum and final post-unload readings follow. Memory in MiB.

| Metric | First | Median | P95 | Max | Last |
|---|---:|---:|---:|---:|---:|
| Child working set | 77.84 | 86.72 | 92.81 | 96.46 | 86.94 |
| Child private | 37.16 | 40.71 | 42.46 | 45.25 | 40.80 |
| Child handles | 260 | 271 | 283 | 292 | 266 |
| Child threads | 16 | 14 | 18 | 20 | 13 |
| Runner working set | 74.80 | 61.06 | 78.72 | 78.75 | 61.11 |
| Runner private | 49.73 | 52.22 | 53.34 | 53.50 | 52.23 |
| Runner managed heap | 8.98 | 6.95 | 8.63 | 10.60 | 5.79 |
| Runner handles | 583 | 641 | 647 | 647 | 641 |
| Runner threads | 29 | 36 | 39 | 40 | 36 |

Loaded and post-unload child working-set medians were both 86.72 MiB. Catalog release did not immediately return resident pages. Five-minute private-memory medians were 40.36, 41.63, 40.68, 41.07, 41.03 and 40.41 MiB. Child CPU reached 446.95 s, roughly 24.8% of one logical CPU over the run. Runner cumulative CPU reached 378.77 s including initialization. No child managed heap instrumentation or retained-object analysis.

Runner handle medians were 632, 641, 641, 641, 641 and 641. Generation 2 collection count moved from 1 to 18 while sampled managed memory fluctuated. After revocation, idle wait and confirmed child exit, runner handles were 636, working set 62.16 MiB and heap 5.92 MiB. Early growth followed by a plateau is consistent with initialization and reusable resources. These data do not attribute individual handles, explain all prior repeated-start fluctuations or exclude slow leaks. No sustained growth warranted extending to 60 minutes.

Separate adapter timings below include asynchronous transport and harness work. They are unrelated to the native editor thresholds.

| Group operation | n | Median ms | P95 ms | Max ms |
|---|---:|---:|---:|---:|
| Endpoint | 8888 | 0.68 | 1.28 | 51.31 |
| Schema | 8888 | 0.39 | 0.82 | 18.26 |
| Eight cancellations and a suggestion | 8888 | 3.08 | 6.10 | 45.66 |
| Combined | 8888 | 32.55 | 55.28 | 293.66 |
| DTO batch | 8888 | 27.40 | 48.21 | 428.36 |
| Reload | 8888 | 2.23 | 3.97 | 40.70 |
