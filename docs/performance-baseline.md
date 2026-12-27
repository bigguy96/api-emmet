# Performance baseline · 2026-12-27

Run dotnet build at the root, then npm ci, npm run build and node scripts/validation-benchmark.mjs in extensions/vscode. The [driver](../extensions/vscode/scripts/validation-benchmark.mjs) uses the real Debug server over local stdio and the extension completion model. Remote access is off. No editor rendering time is included. See the [host details](comprehensive-validation-report.md#2-repository-and-environment).

Times in milliseconds show nearest-rank median / p95. The first process is cold with respect to process state only. OS caches were not flushed. Its single value has no percentile interpretation. Five more fresh process starts measure warm-system initialization. The first post-fix run overlapped other validation work. A separate repeat preceded packaging. CPU and disk were not isolated.

| Operation | n | ce2e2d2 | After | After repeat |
| --- | ---: | ---: | ---: | ---: |
| Fresh process | 1 | 292.33 | 298.58 | 833.30 |
| Restarts | 5 | 266.71 / 282.05 | 309.90 / 902.31 | 317.24 / 361.30 |
| smallLoad | 5 | 2.78 / 185.91 | 7.32 / 433.31 | 2.92 / 212.37 |
| weatherLoad | 5 | 10.38 / 49.48 | 20.3 / 77.8 | 11.73 / 47.71 |
| transitLoad | 5 | 144.02 / 205.52 | 175.81 / 318.63 | 155.19 / 440.85 |
| batchLoad | 5 | 9.61 / 16.68 | 106.5 / 276.57 | 29.14 / 41.7 |
| reload | 10 | 11.99 / 17.91 | 44.25 / 140.11 | 35.72 / 78.32 |
| cachedSearch | 20 | 11.01 / 28.62 | 23.33 / 38.08 | 24.21 / 35.42 |
| complete | 20 | 4.51 / 7.47 | 12.73 / 38.96 | 8.62 / 11.85 |
| service | 20 | 15.05 / 19.45 | 5.18 / 8.87 | 4.72 / 6.97 |
| preview472 | 20 | 14.05 / 17.15 | 6.44 / 16 | 4.83 / 43.76 |
| singleDto | 20 | 11.87 / 15.26 | 3.21 / 6.79 | 2.58 / 4.18 |
| dependencies | 20 | 14.17 / 20.35 | 7.92 / 26.53 | 6.3 / 11.09 |
| batch200 | 5 | 94.09 / 114.58 | 164.64 / 176.91 | 140.55 / 172.68 |
| eightParallel | 10 | 36.37 / 52.18 | 31.1 / 34.84 | 28.89 / 34.82 |

Courier 1,835 bytes, SampleApi 58,393 bytes, transit 335,860 bytes with 2,000 operations and batch 18,786 bytes with 200 models were unloaded between load attempts. Reload replaces SampleApi. Search returns 100 transit matches. Completion uses a narrower prefix. Service and legacy preview render GetAlertSeverities including RPC overhead. Single DTO uses WeatherForecast. Dependencies include GetWeatherForecast. Batch checks 200 separate files. Parallel measures wall time per group of eight expansions.

## Interpretation

- Repeated service, legacy preview and single-model medians fell in both runs after reusing parsed templates. No isolated Scriban microbenchmark was taken. Custom directories are still read and checked on selection.
- Search, reload, completion and batch medians increased in both runs. The repeat reduced several deltas but search still took 24.21 ms against 11.01. The search path uses an existing catalog, pages results and sends JSON. No spec reload or backend restart is required per search. The new request length check serializes small request parameters an extra time. Attribution needs matched CPU and allocation traces. Monitor before setting a latency gate.
- The separate compatibility test measured transit search 15.39 / 29.89 and completion 5.75 / 8.20 against historical 3.00 / 10.72 and 2.20 / 8.59 in the [compatibility report](api-compatibility-report.md). SampleApi's 30-call series measured search 1.49 / 12.01, completion 1.90 / 2.91, generation 3.05 / 7.17. Earlier VS Code search was 0.75 / 3.93 and inline generation 3.63 / 14.04. Different runs, query sizes and host contention limit comparison.

## Memory and distribution

Windows tasklist working sets in bytes, sampled idle, before and after parallel generation, were 35,921,920 → 86,700,032 → 90,685,440 before changes and 36,249,600 → 85,798,912 → 86,159,360 on repeat. These include runtime, JIT and catalog data. Two built-in packs are cacheable. Server defaults bound individual inputs and alias count. Large results still allocate a full response buffer.

The transfer test sampled the test process every 10 ms during an 8 MiB non-seekable upload and 32 MiB download. Start, sampled peak and end were 252,694,528 / 255,496,192 / 255,442,944 bytes. Peak increase was 2,801,664 bytes. The pre-change run recorded no increase from 263,208,960. Concurrent tests and sampling make these observations unsuitable as allocation or leak guarantees. Hash checks and code review provide separate streaming evidence. No sustained soak was run. See [package comparison](packaging.md) for compressed sizes.
