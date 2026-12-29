# Validation matrix · Visual Studio 0.4.0

Observed on Windows x64 with Visual Studio Community 2026 18.13.2, isolated ApiEmmet13B. All host actions below used synthetic data, DTE, UI Automation or the isolated test driver. No physical keyboard session was performed. The driver and synthetic solution are excluded from the product. Only ignored local evidence uses machine paths.

## Host acceptance

| Prompt items | Evidence | Result and boundary |
| --- | --- | --- |
| 1–4 | Start HostTest, query status, enable, select Smart.yaml, authorize local load, expand in Gate | No backend before consent. One installed-relative private server after enable. SDK net10.0 detected. |
| 5–6 | GetWidget, JSON GET | Direct configuration with the single supported format, Preview, no extra choice. First preview window appeared in 391 ms in the exploratory run. |
| 7–9 | Key, Bearer, Both | Reviewed provider-generated key, bearer and both in source. Summary identifies both schemes. No credential entry. |
| 10 | Either | Selected JWT branch via OR selector. Bearer present, key absent. All three branches of the separate Publish fixture exercised headlessly. |
| 11 | Both | Optional X-Extra present by default. Toggling off removed it and retained X-Required. Synthetic description token was redacted. |
| 12 | Choose | Selected text/plain for request and response. Generated preview. Unsupported XML excluded in adapter test. |
| 13–14 | Upload and Download | Multipart content with companion code and protected ResponseHeadersRead shown. Owned download and multiple files also exercised headlessly. |
| 15–16 | Create with csharp-service and with-dtos | JSON media, source list, dependencies and copy action shown. Insertion disabled for companions. Individual clipboard contents were not rechecked. |
| 17–18 | Both after Back | Old Insert action gone. Regenerated, inserted both schemes without the optional header, preserved trailing comment. One Edit.Undo restored exact original text. |
| 19–21 | Legacy SDK project, then traditional Classic | SDK net472 detected with C# 7.3 and Newtonsoft.Json. Combined security and download preview passed. Classic initially failed identification, then detected v4.7.2 after root moniker fix. Classic was checked for detection. |
| 22–24 | Mixed solution with Multi | net10.0 and net472 list required manual choice. Explicit legacy profile generated key code. Modern project allowed legacy request override. |
| 25–26 | Invoke Preview then activate another project's Both.cs via DTE | Project changed warning, configuration retained, no Insert action. No stale mutation. Pending RPC invalidation also tested with a deterministic stalled stream. |
| 27–28 | Isolated Native driver adapted to the disposable solution, Courier and Archive | Six exact commits, 11 automatic colon lists, rapid input, Escape, switch and buffer cancellation passed. Roslyn returned WriteLine in method context and signature help was active. See [timings](visual-studio-intelligent-generation-performance.md). |
| 29–32 | Reload, unload, restart, solution close and process exit | All three stale segment commits refused. Restart replaced the child and removed expansion availability. Closing disabled restart and left zero child servers. Both final host and owned child exited. Original experimental probe restored. |

These observations span three builds. The final host rechecked Classic, SDK selection and combined preview after the root and summary fixes. Native timing used the prior build with identical completion sources. The archive then received a compiler path mapping change. No clean install or direct installation of the final archive was performed.

## Automated checks

| Suite | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| Shared solution including Core, CLI, RPC and contracts | 168 | 0 | 0 |
| VS Code including TypeScript build | 26 | 0 | 1 |
| Visual Studio adapter, Windows net472 | 89 | 0 | 0 |
| Total | 283 | 0 | 1 |

The baseline had 168, 27 and 75 passes. Fourteen adapter cases were added. The VS Code HTTPS opt-in test was skipped because the development certificate was untrusted and real external APIs were excluded. The ordinary HTTPS preflight failed trust validation. No trust store changes or certificate validation bypass were used for that suite. TypeScript and ESLint succeeded. Both solution and desktop builds ended without warnings or errors.

An initial parallel adapter run passed 84 and failed five at Session.ConnectAsync's 10-second startup deadline. Limiting xUnit parallelism to two and running the adapter suite separately passed all 89. Simultaneous process launch and inventory checks are a plausible cause. No production timeout or integrity checks were relaxed. The first archive scan detected an absolute PDB path. The compiler now maps project paths and the scan passed.

[ProjectTests](../extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests/ProjectTests.cs) checks literal targets, ambiguity, switching and precedence. [SecurityFormTests](../extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests/SecurityFormTests.cs) exercises provider support, anonymous overrides, inheritance, all Publish branches including Basic, query and cookie keys, OAuth and OIDC metadata, header conflicts, control and format characters, malformed media and redaction. [IntelligentTests](../extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests/IntelligentTests.cs) covers option selection, compatibility, revisions, timings and matrix generation. CatalogTests adds three pending-request cases. ServerProtocolTests verifies the optional parameter description over stdio.

## Independent consumers

Run the [consumer script](../extensions/visualstudio/tests/verify-consumers.ps1) with -Intelligent after adapter tests. Inputs are generated via the production catalog and generation form using [Smart.yaml](../extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests/Fixtures/Smart.yaml). Each operation gets a separate project and all its companion files. There are no API Emmet project or assembly references.

| Consumer target | Language and dependencies | Compiled | Runtime |
| --- | --- | ---: | --- |
| net10.0 | C# 14, Microsoft.NETCore.App, System.Text.Json, System.Net.Http | 12 | Multipart preserve and raw transfer with cancellation |
| net472 | C# 7.3, System.Net.Http, Newtonsoft.Json 13.0.4, Microsoft.NETFramework.ReferenceAssemblies.net472 1.0.3 build-only | 12 | Same two uploads, combined authentication with required and optional headers, protected owned download |

GetWidget, Create, Key, Bearer, Both, Either, Choose, Upload, Batch, Raw, Form and Download compiled on each target with zero warnings and errors. Six [loopback consumers](../extensions/visualstudio/tests/Loopback.cs.txt) executed. Both verified the key, bearer and two header values on the same TLS request. Download read two bytes through EOF and disposed the result. Upload checked multipart field, filename and stream preservation. Raw checked content type, transfer disposal and pre-cancellation. The initial TLS harness timed out. In-memory reimport of a short-lived synthetic certificate and a test deadline resolved it. Legacy TLS tests pin only that certificate in their own process. No real credentials or external calls. Other operation and profile combinations are compilation evidence only. No large-file stress, OAuth login, long-running midstream cancellation or redirect fault injection was performed in this host pass.

## Manual follow-up

Use the [checklist](visual-studio-manual-test-checklist.md) for linked and shared documents, miscellaneous buffers, unsaved projects, active build-configuration changes, slow providers, physical keys, other extensions, screen readers and high contrast. Keep clean-machine distribution and uninstall certification in 13C.
