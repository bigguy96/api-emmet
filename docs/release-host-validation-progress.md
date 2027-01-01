# 13C.2 host validation progress

## G complete · 2027-01-01

Resumed clean on feature/visual-studio-integration at d17be7b. Retained the completed 305-test regression, lifecycle, native and 30-minute results. Reconciled hvFinal logs, consumer lists, Gate logs and session CSV. The existing Code package log showed successful completion. The standalone verifier confirmed 11AE7F2B with 336 entries. The exact archive passed the isolated installed launcher in trusted and restricted modes with no remote URL. Cleanup passed. VS archive B224CB54 matched the recorded desktop verification and build output.

Compared both 271-file inventories and all notices. Three first-party binaries differ only in build identifiers as detailed in the [consolidated report](release-host-validation-report.md). Verified both template packs and checked archives for local paths and test payloads. Removed a redundant development-only VSCE lock entry after comparing offline npm ci dry runs in disposable copies. The shipped runtime excludes these build tools. Retain a fresh audit and clean installation check for 13C.3.

Closeout files are the consolidated report, this tracker, the matrix, the findings register and extensions/vscode/package-lock.json. No runtime source changed. No validation jobs remain. Keep [manual sign-off](release-manual-signoff-checklist.md) as Not Tested. Independent certification is restricted to isolated validation. No public distribution. Earlier entries record intermediate states.

## A in progress

Clean feature/visual-studio-integration at 4c1d628. Reviewed instructions, 13C.1 reports, earlier matrices, debt, design, manual checks, probe and adapter code. Historical logs and both archive hashes agree with the baseline. Closed-hive desktop build deployed to ApiEmmet13B. 297 archive entries match including the adapter, manifest, backend and notices. Container metadata differs, investigating. No primary installation. B–G pending. Physical input and assistive technology require maintainer observation. Resume with the isolated setup in the user guide and testing strategy.

## A complete · B and D first pass · C/E active · F sustained run active

All 271 installed backend files matched stage-zR3K0G. Installer JSON has differing generated extension directory names. No backend on status or denial. Approved Gate solution loaded Courier and Archive. Native driver completed, six exact segment commits, normal Roslyn suggestions and automatic and explicit help. One 264 ms automatic sample, repeat planned. Editor Gate completed through solution switch. Updated tests/Host/Gate.cs for the optional form parameter and tests/Host/Native.cs for timings and coexistence. ReleaseSoakTests.cs now supports one continuing child. Smoke passed, session-1800.csv recording. HV-01 unnamed read-only details field observed via UIA in load and preview. Next rebuild the shell and verify accessible names, mixed projects and reviewed output. Manual tests outstanding.

## C–F ongoing · configuration remediation

Smart, Courier and Ledger loaded through the local picker. Rebuilt shell exposes named authorization and generated source fields. HV-02 reproduced on the interim 30CF076B build. Switching Debug to Release after review created two files despite the change. Changed destination and replaced folder both left zero files. Updated ProjectContext and ProjectReader, added project and output checks. Targeted tests passed 11/11. Rebuilt, verified and deployed ADC54F33 to the suffix. Repeat pending. Two experimental hosts had separate children and catalog state. Abrupt exit of Gate stopped only its child. HV faulted after controlled child kill and restarted empty, solution close stopped its child. Dev certificate is untrusted. Keep live HTTPS blocked.

## C/D controls passed · E automation passed for names · F active

299 installed files match ADC54F33 including all 271 backend entries. Host rejected Debug → Release and changed-document plans with zero files. Repeated with empty selection, also zero. Stable controls produced two byte-identical sources and one DTO. Second review reported conflicts. Mixed project results and 14 timed previews in ignored HV/profiles.log. Both profile overrides, explicit OR selection, endpoint search, schema batch and starter generation exercised. Installed-host driver now checks reconnect and packaged file writer. All five isolated Code runs passed. Next verify inclusion, pack activation, extended broker scenarios and sequential regression. No physical input recorded.

## D–F extended host evidence · G preparation

Configuration change blocked insertion with a warning. No save and original abbreviation still selected. Project change and solution revocation created no files, closed the dialog and stopped the backend. All seven project hashes intact. SDK exclusion, traditional and linked Build Action checked via explicit item queries after generation. Two reviewed consumers compiled. Pages fixture retained 72 operations on invalid reload. Scaffold produced 13 files. Pack validated, activated, previewed, reloaded and unloaded.

Final Gate launch used the custom pack for Native then reloaded Courier after restart. 31 warm automatic samples at 63/74/83 ms median/P95/max. Eight exact segment commits. Extended Gate passed through switch including LF, reverse selection and stale profile. Session passed 19 minutes with one child so far. Next finish performance/host controls, sequential regression, package checks and reports. No certificate change, signing, publication or primary install.

## B–E automated portions complete · F session active · G queued

Repeated restart and close during Starting, zero child processes under Gate. Selected CargoAddress and DispatchRecord, created two files in each of five new directories and previewed endpoint dependencies. The timing helper initially selected a label instead of an Edit. Retried against the named Edit, no failed writes. The 50-project solution required manual selection. A shared project reported P1, P2 and shared. An empty-selection switch to P1 wrote nothing. Unloading P2 removed it from ownership. P2 source then required a choice. All disposable VS processes closed. More than 1,900 single-child rounds observed. Final regression is queued for successful shutdown. Changes include adapter configuration and WPF labels, test probes, installed Code driver, release reports, both guides and plans, testing, security, filesystem, debt, READMEs and changelog. Manual sign-off remains open.

## Resume commands

Run from the repository root in PowerShell 7 with desktop MSBuild, .NET SDK and Node on PATH. Use only the authorized experimental suffix. The local artifacts contain machine-specific diagnostics and are ignored. Do not commit or publish them. Consult the [matrix](release-host-validation-matrix.md) for probe setup. The host test launcher requires VS_CODE_EXECUTABLE pointing to the local VS Code executable.

- Session smoke or rerun only if needed — set API_EMMET_SESSION_SECONDS to 5 or 1800 and run `dotnet test extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests --filter FullyQualifiedName~SustainedSession`. Clear the setting before regression.
- Shared — `dotnet build` then `dotnet test --no-build`. Build `extensions/visualstudio/tests/HttpsFixture` first for Node TLS. Follow [conditional variables](visual-studio-testing-strategy.md) for both fixture port and junction.
- Code — `npm.cmd --prefix extensions/vscode run lint` then `npm.cmd --prefix extensions/vscode test`. Clear fixture variables. Run `npm.cmd --prefix extensions/vscode run test:host` separately with API_EMMET_TEST_RESTRICTED, API_EMMET_TEST_PROFILES or API_EMMET_TEST_COMPATIBILITY set to 1 for each variant. Clear them between runs.
- VS — `msbuild extensions/visualstudio/src/ApiEmmet.VisualStudio/ApiEmmet.VisualStudio.csproj /t:Build /p:DeployExtension=false`, `dotnet test extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests`, then `pwsh -File extensions/visualstudio/tests/verify-consumers.ps1 -Intelligent` and repeat with -Advanced.
- Archives — `pwsh -File extensions/visualstudio/packaging/verify.ps1`. After a passing suite run `npm.cmd --prefix extensions/vscode run package -- --target win32-x64 --skip-tests`. From extensions/vscode use `npm.cmd run test:installed -- --vsix ../../artifacts/vsix/api-emmet-0.1.0-win32-x64.vsix` in the test launcher only. Never set an external HTTPS URL.

## F complete · G regression passed · package checks active

SustainedSession passed at 1,800,059 ms, 2,222 rounds, zero pending after all unloads, child exited. Trusted and restricted Code windows also passed while running concurrently. Sequential shared 170, Node 33 and adapter 102 passed, total 305 unique, no skips or failures. Both TLS fixture and junction assertion ran. Consumers compiled 24 + 10, six loopbacks passed. Final Visual Studio archive B224CB54 passed verification. Compared to the preserved live-tested ADC54F33 archive, 298 identical entries and two installer JSON differences confined to the generated directory name. No runtime differences. VS Code packaging and final checks pending.
