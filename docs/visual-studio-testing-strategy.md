# Test strategy and Prompt 13C validation plan

The [distribution matrix](release-distribution-validation-matrix.md) separates installation checks from the previous host suite. For negative ZIP checks run extensions/visualstudio/packaging/test-distribution.ps1 in PowerShell 7 after paired verification. Use a fresh isolated root and inspect rejection logs.

## 13C.2 single-process reuse

Set API_EMMET_SESSION_SECONDS to 5 and then 1800. Run `dotnet test extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests --filter FullyQualifiedName~SustainedSession` after staging. Clear the variable for regression. Each run keeps one child and one authorized starter pack. Compare loaded and post-unload rows in bin/Debug/net472/session-SECONDS.csv. The final host rows follow child exit. Use [host performance](release-host-performance-report.md) for measurement boundaries and the [manual checklist](release-manual-signoff-checklist.md) for physical interaction.

## Release soak and interruption checks

Use the staged build and fixture setup below. In a normal Windows test process set API_EMMET_SOAK_SECONDS to 5, then 900, and run dotnet test extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests --filter FullyQualifiedName~ReleaseSoakTests. The maximum configured duration is 1,800 seconds plus completion of the last cycle. Clear the variable before regression for one smoke cycle. Read bin/Debug/net472/soak-SECONDS.csv. Measure idle and post-unload resources separately. The harness records the test process managed heap, not the child heap. InterruptionTests require NTFS access rules and hidden Windows PowerShell. They restrict a fresh temporary directory and terminate only their own synthetic owner. See the [release matrix](release-validation-matrix.md).

## Reproduce the advanced tests

Stage the server first. Use PowerShell 7 on Windows, a fresh test output directory and a new artifacts junction name. Run the suites sequentially. These commands set test-process environment variables only. The fixture binds loopback and trusts one temporary certificate inside its own HTTP client. A port collision requires another unused port.

~~~powershell
$fixture = (Resolve-Path extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests/Fixtures).Path
$link = New-Item -ItemType Junction -Path ("artifacts/test-link-" + [guid]::NewGuid()) -Target $fixture
$env:API_EMMET_TEST_JUNCTION = $link.FullName
dotnet test extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests
pwsh -File extensions/visualstudio/tests/verify-consumers.ps1 -Advanced
$env:API_EMMET_FIXTURE_PORT = '51837'
$env:API_EMMET_TEST_REMOTE_URL = 'https://127.0.0.1:51837/spec'
npm.cmd --prefix extensions/vscode run lint
npm.cmd --prefix extensions/vscode test
~~~

The adapter test build produces HttpsFixture. Without the junction setting the conditional junction assertion does not run. Without the URL setting VS Code skips the live remote test. Do not interpret a skipped test as coverage. See [0.5.0 matrix](visual-studio-advanced-customization-validation-matrix.md).

For 0.4.0 run adapter tests with the checked-in two-thread limit before `pwsh -File extensions/visualstudio/tests/verify-consumers.ps1 -Intelligent`. Use clean ignored output for new matrices. Exercise [the host checklist](visual-studio-manual-test-checklist.md) only in an authorized disposable hive. Distinguish [compilation, runtime and UI evidence](visual-studio-intelligent-generation-validation-matrix.md).

For 0.3.0 use the [native test matrix](visual-studio-completion-validation-matrix.md), [timing methodology](visual-studio-completion-performance.md) and [host reproduction steps](visual-studio-manual-test-checklist.md). The independent verifier's -Completion option compiles the six suggestion-derived cases after running CompletionWorkflowTests.

> The [MVP matrix](visual-studio-mvp-validation-matrix.md) distinguishes real shell checks, controlled transports and headless process tests. After GenerationTests run pwsh -File extensions/visualstudio/tests/verify-consumers.ps1 for isolated compilation. This script does not launch the generated programs.

## Prompt 13B gates

| Environment | Coverage | Required evidence |
| --- | --- | --- |
| Headless .NET and Node, GitHub Actions | Existing server and client contract replay, malformed frames, unknown fields, concurrent IDs, canceled requests, timeout and older capabilities | Build and versioned fixture results. No IDE or public internet dependency for local fixtures |
| Windows CI with Framework references | Fake session owner and editor values, partial reads, overflow before allocation, request scheduling, stale epochs, fake clock, denial before reads, settings precedence, path collisions, linked targets, detection XML and explicit overrides | No leaked work, no accidental disk changes, bounded queues and actionable errors |
| Windows CI with restored VS build tooling | Compile VSIX, archive allowlist and hash inventory, self-contained process replay with PATH restricted, crash, EOF, restart, package corruption | Reproducible build logs and artifact. Verify runner components first. Provision a dedicated runner when unavailable |
| Dedicated interactive 2026 experimental instance | Commands, MEF loading, project events, native picker, editor selection, CRLF/LF and tabs, unsaved documents, close/reopen, Undo, stale results, cancellation, trust revocation | Screenshots or assertions on real buffers, explicit negative checks, no cross-solution state |
| Dedicated manual installation | Actual C# IntelliSense, snippets, Copilot if available, keyboard settings, accessibility and two simultaneous instances | Per-build matrix of observed interactions. Automated commands alone cannot establish key behavior |

Use the existing [regression suite](regression-test-matrix.md) for schema semantics, auth, files and serializers. The adapter must prove that choices reach the correct request and output goes to the correct buffer. Avoid cloning the generator test matrix. Include deterministic Courier, Archive and malformed inputs plus live SampleApi on loopback. Use only synthetic credentials in controlled applications. Remote testing needs independent explicit approval.

## Prompt 13C · validation and distribution

1. Freeze the candidate, package inventory, SDK versions and support matrix. Build in a clean authorized Windows environment. Audit dependencies, notices and secrets. Block on unresolved license, publisher, signing or policy requirements before public distribution.
2. Run shared regression once for the release candidate. Validate both compiled target consumers using their real references. Exercise DTO dependencies, authentication choices and transfers through representative Visual Studio workflows. Reject unsupported contracts without file writes.
3. Execute the [host experiments](visual-studio-feasibility-report.md) on the lowest supported 2026 build and current serviced x64 build. Record Community, Professional and Enterprise results separately. Test SDK, classic, multi-target, linked and unsupported projects.
4. Verify ordinary typing and acceptance with IntelliSense alone, then available third-party extensions. Test denied launch, disallowed paths, remote redirects, unapproved packs, edit races, process crash, cancellation and corrupted package behavior. Fail on secret exposure, unauthorized I/O, wrong-buffer edits or orphan processes.
5. Measure cold and warm startup, 2,000-operation search, cancellation, batch DTO output, memory over repeated reloads and UI latency separately against [budgets](visual-studio-backend-lifecycle.md). Record median and p95 including sample count and hardware. Investigate regressions before approval.
6. Install the final artifact in a disposable clean instance outside the checkout. Verify offline local use, disable, reload, upgrade from the previous candidate, rollback, uninstall and child cleanup. Preserve logs and SHA-256. Reverify the signed bytes if signing is approved. Document skipped coverage and unresolved defects. Make a separate release decision. No automatic Marketplace upload.

## 13A targeted evidence

Existing solution built with zero warnings and errors. Filtered ServerProtocolTests and ProfileTests passed 26/26. TypeScript build and ESLint passed. Node backend, transport and editor-model tests passed 15/15. These are automated headless results only. No shared production code changed. The [earlier full suite](comprehensive-validation-report.md) remains separate.

### Reproduction and timing issue

From the root run dotnet build --no-restore on a restored checkout, then dotnet test --no-build --filter "FullyQualifiedName~ServerProtocolTests|FullyQualifiedName~ProfileTests". From extensions/vscode after locked dependency installation run npm run build, npm run lint and node --test out/test/backend.test.js out/test/transport.test.js out/test/editor-model.test.js.

The first .NET pass was green. A repeat failed the existing RejectsUnsafeExpressionsAndBoundsWorkEvenWithoutOutput cancellation assertion (25/26 passed). Two of three isolated repetitions also finished without observing cancellation. The test's 40 ms timer could race bounded generation. The test now asserts a generation is pending before explicitly canceling it. The separate no-cancellation render bound and diagnostic assertions remain. Five isolated attempts and the final 26-test run passed. This tests cancellation of an outstanding generation, without asserting which internal render stage was executing. The runtime was unchanged.
