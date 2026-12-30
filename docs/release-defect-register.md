# Release defect register | 13C.1

All six findings are closed for the tested candidate. Severity reflects pre-fix impact. No Critical defect was confirmed. Links to local logs are relative to the ignored artifacts directory. Successful checks do not certify untested environments.

## RC-01 • High • VS Code DTO destination

Reproduce with dto-files.test.ts by requesting New.cs before an existing file, renaming the selected parent during the conflict prompt, then recreating its path. Expected no files in the replacement. Observed New.cs there before detection of the missing conflict. The canonical string stayed constant across directory replacement, permitting a write outside the reviewed directory identity.

Required and implemented in dto-files.ts — compare the original device, inode, directory type and birth time on each iteration, verify canonical path and trust, and check trust again before writing. The regression failed with [New.cs] and now passes with an empty replacement and intact original. All three targeted DTO tests passed. Path checks cannot atomically exclude same-user races. Explicit single-link replacement by user confirmation is existing VS Code behavior.

## RC-02 • Medium • Server response allocation

Serialize a 17 MiB result using StdioMessageHandler. Previously an unrestricted ArrayBufferWriter could grow through serialization and send a result larger than the VS reader accepts. Expected a correlated bounded error before any frame bytes escape. Bound both reservations and cumulative bytes. Implemented a 16 MiB wire ceiling with a separate bounded UTF-8 reservation budget. OversizeResultReturnsOnlyBoundedError exposed a wrapped JsonException in the first fix (rcC.log). Handling that wrapper and checking cumulative growth passed 13 server cases (rcC2.log). Serialization buffers are only one component of memory usage. Retire uncertain mutations.

## RC-03 • High • VS Code response framing and pending calls

A configured peer can supply a huge length or unbounded header. The dependency buffers until completion. Repeated canceled reads can leave unresolved RPC promises because abort only ends the local race. Expected a bounded connection lifetime for these cases. Added a streaming header guard before the library, 4 KiB and 16 MiB limits, fail-closed timeouts, a 128 unanswered call ceiling and retirement for ambiguous mutation failures. Duplicate lengths, long headers and excessive length tests pass before body receipt. A separate six-response 2 MiB control passed (rcLarge.log). A healthy peer under extreme concurrency can require reconnecting. These limits do not sandbox an executable.

## RC-04 • Medium • VS Code disconnect while writes are queued

Cancel 128 reads to a silent peer and issue one more request. Expected controlled retirement. Observed an unhandled ERR_STREAM_WRITE_AFTER_END during the new stress test. vscode-jsonrpc 8 rethrows from an async promise executor after write rejection. Route write failures through connection disposal to reject all pending work. Implemented BackendWriter and verified unanswered canceled reads plus seven transport cases (rcTransport.log). Keep the regression when upgrading the library.

## RC-05 • High advisory • VSSDK dependency graph

With VSToolsPath set, query both classic projects using dotnet package list --no-restore --include-transitive --vulnerable. Expected patched references. Microsoft.VisualStudio.SDK resolved MessagePack 2.5.192, flagged by 12 advisories including two High (rcSdkBefore.json). A dependency graph finding does not establish reachable deserialization in the extension. Pin 2.5.307 privately, matching the server, with runtime assets excluded in both projects. Restored and rescanned both graphs with no matching advisories. See [audit](release-dependency-audit.md). Host servicing remains independent.

## RC-06 • Medium • Packaging and developer path disclosure

Run a Release build with symbols, then publish without symbols from the same output tree. The first VS Code archive reused an incremental Core assembly containing a local PDB path. Expected no developer-specific metadata. The old archive passed the allowlist but failed the new binary gate (rcOldVerify.log). Previous VS staging was also susceptible to reuse. The temporary affected artifact was superseded before distribution.

Give each publisher an isolated artifacts directory, read notices from its own assets file, and inspect both first-party DLLs during VS Code verification. The Visual Studio verifier already checks first-party binary paths. Independent directories removed the leak but changed source-generated regular expression identifiers. Mapping each build directory to the same virtual path produced matching hashes in a two-directory trial. Recheck package contents after every rebuild. This does not guarantee byte-identical ZIPs, timestamps or future compiler output. Upstream DLLs can retain vendor build paths.

## Evidence exclusions

The sandbox VSTest handshake abort in rcB.log happened before test execution. The same compiled tests passed with normal loopback access (rcB2.log). The prior 13B.3C stale-document defect remains closed for its demonstrated scenarios. Routing policy, physical disk exhaustion and host coverage are release constraints, not additional confirmed implementation defects.
