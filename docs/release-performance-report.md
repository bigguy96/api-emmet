# Release performance and resource observations

Windows x64, Framework 4.7.2 Debug adapter code under VSTest, private win-x64 .NET 10 Release process, Node 22.22.0, SDK 11.0.101. Milliseconds, average of the two middle observations for even counts and nearest-rank P95 from raw samples. Small samples have P95 equal to maximum. Cold means first process in this measurement, without clearing caches. No physical input or UI paint was timed. The machine was shared with builds and audit work during the soak. No security checks disabled.

## Headless VS Code transport

The existing validation-benchmark.mjs uses a Debug framework-dependent server, a 60 s benchmark timeout, and a different startup path from Visual Studio. Four simultaneous catalogs cover Courier (1,835 bytes), Weather (58,393), 2,000-operation transit (335,860) and 200 models (18,786). Each load observation except the last includes unloading. Cached transit search returns 100 items. Eight parallel expansions are measured as a group. Local evidence in artifacts/rcBenchmark.json. Working set was 36,458,496 bytes idle, 89,575,424 before concurrency and 89,886,720 after.

| Operation | n | Median | P95 | Max |
| --- | ---: | ---: | ---: | ---: |
| First start | 1 | 233.43 | 233.43 | 233.43 |
| Fresh process, warm caches | 5 | 223.29 | 284.64 | 284.64 |
| Small load | 5 | 3.54 | 155.40 | 155.40 |
| Weather load | 5 | 11.73 | 49.75 | 49.75 |
| Transit load | 5 | 120.37 | 134.77 | 134.77 |
| Batch load | 5 | 6.98 | 14.45 | 14.45 |
| Reload | 10 | 9.89 | 14.20 | 14.20 |
| Cached search | 20 | 7.26 | 8.85 | 11.82 |
| Completion model | 20 | 2.85 | 3.69 | 9.48 |
| Service | 20 | 1.94 | 3.03 | 6.20 |
| Framework preview | 20 | 1.92 | 13.16 | 19.21 |
| Single DTO | 20 | 1.04 | 1.68 | 30.06 |
| Dependencies | 20 | 2.57 | 4.95 | 12.92 |
| 200 separate DTOs | 5 | 41.58 | 55.55 | 55.55 |
| Eight parallel | 10 | 11.25 | 13.08 | 13.08 |
| Synthetic 2 MiB reply | 6 | 14.00 | 15.46 | 15.46 |

The last row is a separate Node peer (rcLarge.log) and includes JSON serialization and parsing. The 17 MiB rejection is a correctness test. Historical native automatic colon completion was 63 ms median and 66 ms P95 in 0.5.0. The headless completion number cannot be compared to keyboard-to-ItemsUpdated latency. Repeat native timing in 13C.2.

## Owned Windows server cycles

ReleaseSoakTests includes startup verification, two APIs, starter validation and activation, four groups of query, cancel, render, batch and reload per process, then unload and revocation. Typing means eight canceled suggestion attempts followed by a successful one. Each canceled operation can race success. Combined and DTO include custom rendering. First-use work is mixed with warm work. The pause between cycles is 500 ms.

| Operation | n | Median | P95 | Max |
| --- | ---: | ---: | ---: | ---: |
| startup | 499 | 347.31 | 444.54 | 722.95 |
| load | 499 | 125.24 | 173.72 | 361.64 |
| second | 499 | 30.51 | 42.05 | 92.88 |
| pack | 499 | 49.17 | 62.73 | 152.34 |
| endpoint | 1996 | 1.09 | 49.13 | 123.46 |
| schema | 1996 | 0.65 | 9.69 | 28.61 |
| typing | 1996 | 2.32 | 14.26 | 37.53 |
| combined | 1996 | 33.94 | 217.06 | 421.75 |
| dto | 1996 | 32.61 | 41.74 | 117.81 |
| reload | 1996 | 2.39 | 4.24 | 21 |

Three cycles passed the 5 s smoke. The extended run passed in 15 min 1 s with 499 unique owner cycles and 1,996 groups. Last resource row at 900,710 ms. One child per session, 499 verified exits, zero pending after every unload and no surviving backend at the end. First combined render per child had a median of 196.10 ms versus 33.65, 29.45 and 33.75 ms for subsequent positions. This explains much of the combined tail. Wall time includes renderer and process warm-up. No causal allocation trace was collected.

| Post-unload metric | n | Median | P95 | Max | First / last 25 medians |
| --- | ---: | ---: | ---: | ---: | --- |
| Child working set MiB | 499 | 75.10 | 77.48 | 80.16 | 75.11 / 75.10 |
| Child handles | 499 | 260 | 263 | 266 | 260 / 260 |
| Child CPU ms per lifetime to sample | 499 | 1031.25 | 1281.25 | 1890.63 | 1062.50 / 1000 |
| Test runner working set MiB | 499 | 77.39 | 78.33 | 79.48 | 76.55 / 78.31 |
| Test runner handles | 499 | 651 | 669 | 701 | 608 / 669 |
| Test runner managed heap MiB | 499 | 6.88 | 8.77 | 10.48 | 7.08 / 6.88 |

Runner samples follow child exit. Cumulative runner CPU reached 139.11 s including harness work. Child CPU is process time, potentially across several cores. No child heap measurement. In successive 50-cycle blocks (last 49), runner median handles were 613, 652, 652, 651, 657, 651, 651, 621, 631 and 669. Counts fell and rose again while the managed heap remained near its starting range. This does not show steady per-cycle leakage. The net increase warrants longer same-process testing and handle-type tracing in 13C.2. No assertion of long-term stability.

## Final adapter regression

AdvancedTests.Measurements used two aliases and the same additional 80 schema fixture as 0.5.0. Each destination uses a synthetic project callback. See bin/Debug/net472/AdvancedEvidence/timings.txt and https-timing.txt.

| Operation | n | Median | P95 | Max |
| --- | ---: | ---: | ---: | ---: |
| Concurrent starts | 3 | 1251 | 1251 | 1251 |
| Pack validate | 6 | 29.65 | 54.66 | 54.66 |
| Activate | 6 | 6.05 | 8.80 | 8.80 |
| Reload | 6 | 33.02 | 53.46 | 53.46 |
| Suggest with pack | 6 | 1.43 | 55.75 | 55.75 |
| Small list | 6 | 0.60 | 9.96 | 9.96 |
| Small batch | 6 | 25.44 | 133.72 | 133.72 |
| Small plan | 6 | 1.01 | 2.73 | 2.73 |
| Small create | 6 | 17.25 | 21.14 | 21.14 |
| Larger list | 6 | 0.95 | 2.05 | 2.05 |
| Larger batch | 6 | 54.34 | 63.83 | 63.83 |
| Larger plan | 6 | 5.52 | 7.26 | 7.26 |
| Larger create | 6 | 410.93 | 437.48 | 437.48 |
| Loopback TLS | 6 | 3.01 | 109.43 | 109.43 |

Compared with [0.5.0](visual-studio-advanced-customization-performance.md), larger batch median rose 1.26 ms from 53.08 and file creation fell 13.14 ms from 424.07. Three simultaneous starts took 1250, 1251 and 1251 ms versus approximately 1290. No startup deadline change. These are small samples under different background loads, insufficient to infer a sustained improvement or regression.

### Packaging recheck

The preceding adapter table records the sequential regression before RC-06 packaging remediation. Its timing file is preserved in artifacts/rcFirstTimings.txt. A second full adapter run on the final isolated build passed all 100 cases. Three simultaneous starts took 680, 569 and 710 ms (median 680, P95 and maximum 710). Six larger batches gave 58.53 ms median and 69.74 ms maximum/P95. Six larger plans measured 5.40 and 7.68 ms. Creation measured 421.28 and 443.25 ms. The variation between runs, especially startup, cautions against treating any single run as a target. The soak was not repeated for a packaging-only compiler path change.
