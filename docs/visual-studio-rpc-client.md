# Managed v1 client · Prompt 13B.1

[RpcClient](../extensions/visualstudio/src/ApiEmmet.VisualStudio/Backend/RpcClient.cs) is internal to the Framework 4.7.2 adapter. The [server contract](json-rpc-protocol.md) is authoritative. No server or wire change was needed.

## Transport choice

The installed IDE exposes StreamJsonRpc 2.x. The server uses 2.26.150. Replaying arbitrary string and integer IDs, enforcing preallocation limits and controlling exact stdio framing would still require a checked message handler and integration with host assembly binding. The adapter uses a small bounded client and the shell-provided Json.NET assembly instead. The headless harness references Newtonsoft.Json 13.0.4. This is a design choice, not evidence of an incompatibility in StreamJsonRpc. Revisit if subscriptions, outbound notifications beyond cancellation, or bidirectional methods become necessary.

## Invariants

- The owned child receives private stdin, stdout and stderr. A buffered single reader accepts ASCII headers ending in CRLF CRLF within 4,096 bytes. Require exactly one positive decimal Content-Length and bounded UTF-8 body. Maximum response 16 MiB before body allocation. Reject invalid encoding, duplicate JSON keys, nonobject envelopes, wrong version, invalid IDs and missing or conflicting result/error fields. Depth is limited to 64. Json.NET parsing is not a strict JSON grammar validator.
- One semaphore serializes frames, with independent concurrent response tasks. Use generated monotonic integer IDs for production. Explicit IDs are for fixture replay and must be unique throughout that stream. Numeric 1 and string "1" are distinct. Unknown and late IDs are ignored. Unknown optional members are tolerated. Disconnect, invalid framing and EOF fail pending calls with a fixed error.
- The handshake requires ApiEmmet.Server, version 1, remoteLoading false and a usable maxMessageBytes. Outgoing bodies are checked against the smaller of the advertised value and 1 MiB. Capabilities are available on the initialized client. Future features must gate each explicit choice. The protocol has no build number so the locally embedded inventory binds the executable and files to the adapter.
- The default deadline is 10 seconds. Caller cancellation or timeout removes the pending entry and schedules $/cancelRequest. Error -32800 becomes cancellation. Other errors preserve numeric code and structured data. Use only trusted event names in diagnostics. No automatic retry. If a future state-changing call times out, invalidate the session before accepting another mutation.
- The production surface invokes initialize and shutdown only. A 2 s shutdown deadline and 750 ms process exit grace precede job disposal. Time limits are cooperative during individual OS file reads. The private process job provides the final termination boundary.

## Evidence

[RpcTests](../extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests/RpcTests.cs) exercises short reads, coalescing, invalid lengths, oversized bodies, JSON failures, typed IDs, races, EOF, deadlines, error handling and incompatible startup. [ProcessTests](../extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests/ProcessTests.cs) replays the [16 shared exchanges](../tests/ApiEmmet.UnitTests/Fixtures/protocol-v1.json) against the self-contained Windows server. The fixture's cancellation notification and response are tested with controlled streams. Calls made in tests do not grant production filesystem access. See [results](visual-studio-foundation-report.md).
