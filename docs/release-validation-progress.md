# Release validation • 13C.1 | 2026-12-29

## A complete • B active • C–F pending

Clean feature/visual-studio-integration at d29867a after 91bb072 and c7f5daf. Reviewed AGENTS, prior 12E and 13B reports, matrices, security, protocol, filesystem, testing, advanced architecture, performance and debt records. Manifest 0.5.0 applies to VS only. Prior artifacts/ac-{sln,shared,build,tests,node}.log corroborate 168 + 97 + 27 passing and clean builds. Verify independently in F. No new test claims yet.

Risk order and resume map

- B extend HttpsFixture and reviewed-output tests, check independent consent, pack limits and log handling.
- C review frame allocation and lifecycle, reproduce gaps with bounded tests. Preserve 10 s startup.
- D controlled smoke and bounded soak. Compare headless times separately from native UI.
- E audit locked inputs, compare protocol and generated consumers, execute loopback only.
- F sequential regression, inspect both archives, consolidate registers. Reuse 13B live evidence including the repaired stale editor gate. No hive deployment planned.

Run from checkout with Windows PowerShell, Node 22 and staged inventory. See visual-studio-testing-strategy.md. New logs under ignored artifacts/rc*. No distribution approval. Private routing and distribution policy reserved for maintainers.

## B complete • C active

Extended tests/RemoteTests, HttpsFixture/Program, PackTests and OutputTests in the VS tree. Five passed including junction with the staged backend outside sandbox (rcB2.log). Sandboxed testhost startup stalled. Explicit loopback-only trust, wrong SAN, expiry, timeout, in-flight revocation, stale pack output and replacement checked. Disk-full and access errors injected at validation only. No isolated volume. Existing host document-switch regression retained. Keep general remote routing closed for distribution pending policy. C addresses unbounded response buffers and pending work.

## C complete • D active

Server StdioMessageHandler and ServerProtocolTests bound serialized results. First targeted run exposed wrapped JsonException, corrected and passed 13/13 (rcC2). Restaged (rcStage). VS Code backend and transport tests bound headers, body and outstanding requests, 7/7 targeted. VS RpcTests added duplicate ID replay. Process, catalog and RPC 39/39 (rcLife). rcB sandbox abort confirmed VSTest handshake, not a backend timeout. No change to startup deadline. No desktop forced termination yet.

## D in progress • E evidence collection alongside bounded wait

ReleaseSoakTests smoke 3 cycles passed, 900 s run started. Logs rcSmoke, rcSoak and VS test bin/Debug/net472/soak-{5,900}.csv. Reproduce with API_EMMET_SOAK_SECONDS=900 and dotnet test <VS test folder> --filter FullyQualifiedName~ReleaseSoakTests. Default one cycle. Wait for process exit before rebuilding these tests. Independent audit work does not exercise backends.

D/E interim. Real temporary-directory ACL denial and abrupt disposable PowerShell owner death between files passed 2/2 (rcInterrupt, Release configuration). No live IDE was killed. VS Code folder substitution reproduced before fix and DTO file tests passed 3/3 after identity checks. NuGet SDK scans initially missed VSSDK targets. Set process VSToolsPath and found 12 MessagePack 2.5.192 advisories in both classic projects, pinned private 2.5.307 with runtime excluded. Restore and rechecks successful. npm audit zero. See rcSdkBefore and rc-vulnerable-*.json.

E interim. CLI published and validate-cli.mjs passed, including disposable conflict replacement as an explicit historical CLI control. protocol-v1.json and three replay tests now compare request 13 with CLI digest and check selected dependency and starter metadata. VS Code replay passed and Release VS bundled replay/TLS passed 2/2 (rcProtocol, rcE). Cancellation stress uncovered RC-04, fixed and verified 8/8 (rcTransport). Additional 2 MiB response control passed (rcLarge). Node benchmark stored in rcBenchmark.json. New findings, dependency, security and matrix documents available. Windows account lacks symlink privilege. No privilege change requested.

D nearing completion. E checked-in SampleConsumer and LegacyConsumer executed against a synthetic local SampleApi process (rcSamples.log). Both uploaded 3 bytes and downloaded 41 with identical per-operation hashes. Independent regenerated projects will build and run after the final adapter tests in F. Updated README files, CHANGELOG, debt, implementation plans, security, output, testing and RPC guidance. Resource summaries pending final CSV.

## A–E complete • F active

Soak passed 499 cycles in 15 m 1 s (rcSoak.log), 1,996 workload groups, all pending counts zero, no surviving backend. Synthetic fixture, sample executions and advisory checks completed. Final commands sequentially dotnet build, dotnet test --no-build, fixture build, npm lint/test with loopback settings, desktop MSBuild rebuild without deployment, VS tests with junction, verify-consumers.ps1 -Intelligent and -Advanced, then archive verification. Logs rcFinal-*.log.

F interim. Sequential run 170 shared + 33 VS Code + 100 VS passed. Builds clean. New 24 + 10 projects compiled and six generated loopbacks passed. Found RC-06 during deep archive review. New VS Code verifier reproduced the rejection against the prior artifact (rcOldVerify). Isolated publish fixed the path. Two-directory Core PathMap trial hashes matched. Repack, affected adapter recheck and final inventory comparison underway. Do not distribute intermediate packages.

## A–F complete • no validation phase running

Final adapter recheck 100/100 against mapped build (rcRecheck.log). Both final archives matched 271/271 backend hashes, passed package gates and scan review (rcArchives.txt, rcFinal-vsix.log, rcFinal-codevsix.log). Staging and packaging scripts now isolate intermediates, map compiler paths and read matching notice inventories. Code gate rejects developer paths. See release-validation-report.md for final digests and CONDITIONAL GO. All eight reports complete. Reuse D and E evidence unless implementation or environment changes. No automatic deployment or source control actions.

Resume with 13C.2 host checks only under the report restrictions. For artifact verification run PowerShell 7 extensions/visualstudio/packaging/verify.ps1 against the current desktop build and node extensions/vscode/scripts/verify-vsix.mjs artifacts/vsix/api-emmet-0.1.0-win32-x64.vsix win32-x64. Raw artifacts are local and may contain private paths. Pending maintainer decisions are routing policy and distribution identity, licensing and signing.
