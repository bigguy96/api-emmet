# Intelligent generation performance

Windows x64, VS Community 2026 18.13.2, Framework 4.7.2 Debug adapter and private self-contained Release .NET 10 backend. Milliseconds. Median averages the middle two for even samples. P95 uses nearest rank. Small host sets make P95 equal to maximum.

| Host observation | n | Median | P95 | Maximum |
| --- | ---: | ---: | ---: | ---: |
| Read project and framework | 12 | 0.403 | 1.088 | 1.088 |
| Command to authentication controls | 6 | 202.53 | 300.54 | 300.54 |
| Preview to readable combined client | 6 | 212.5 | 701 | 701 |
| Same preview after first | 5 | 189 | 245 | 245 |
| Automatic operation completion | 11 | 48 | 74 | 74 |

The disposable host driver timed ReadAsync on the three SDK projects before adding Classic and refining root lookup. It also observed colon command to ItemsUpdated, including debounce. Warm samples were 74, 62, 48, 47, 47, 47, 46, 64, 49, 47 and 45. The [13B.3A reference](visual-studio-completion-performance.md) was 64 median and 89 P95. No warm regression was observed. These runs do not measure physical keys.

The final four-project host included Classic. PowerShell DTE timestamps to UI Automation discovery of the authentication selector gave 286.42, 230.55, 300.54, 174.51, 149.05 and 146.76. Preview invocation to visible HttpClient text gave 701, 236, 189, 150, 245 and 135. UI Automation polling and command lookup contribute overhead. The second pair used SDK net472, others net10.0. Prior simple method previews measured 188 median and 748 max, or 163.5 and 210 after first use. Combined authentication adds inspection, validation and project checks. The warm median difference of 25.5 ms is about one polling interval. Different inputs and small samples preclude attributing it to a specific call. The initial render merits monitoring.

## Local adapter measurements

[ConfigurationLifecycleAndTimings](../extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests/IntelligentTests.cs) used Smart.yaml with one authorized backend and 20 iterations per operation. These targeted samples precede the final suite. Tests emit generation-timing.txt into ignored test output. Inspect retrieves metadata, configure includes resolution and form construction, change toggles and compares options, generate includes reinspection, validation, expansion and preview model construction. WPF rendering is excluded.

| Operation | Median | P95 | Maximum |
| --- | ---: | ---: | ---: |
| Combined auth inspection | 1.224 | 2.082 | 2.639 |
| Upload media inspection | 1.210 | 1.845 | 4.179 |
| Download media inspection | 0.986 | 2.468 | 3.403 |
| Combined configuration | 2.670 | 3.763 | 4.515 |
| Upload configuration | 2.643 | 3.756 | 4.383 |
| Download configuration | 2.058 | 2.742 | 3.159 |
| Change optional headers | 0.010 | 0.024 | 1.778 |
| Generate combined auth | 10.775 | 26.964 | 504.788 |
| Generate multipart | 8.485 | 15.287 | 41.181 |
| Generate download | 7.150 | 8.133 | 12.585 |

The combined method ran first on a fresh backend. Its maximum is consistent with cold template work, though no CPU trace established a cause. No cache or extra process was introduced. Large solutions and slow project-system providers need separate measurements.
