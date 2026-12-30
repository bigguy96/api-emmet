# Reliability assessment • 13C.1

## Session and transport

A private session starts only for the approved solution. Installed binaries and templates must match the embedded inventory. OwnedProcess associates the child with a kill-on-close job at creation and limits inherited handles. Startup still has its original ten-second deadline. An uncertain load, reload or unload must discard the session. Authoritative validation errors may leave the previous revision intact. A process crash requires explicit recovery in Visual Studio. VS Code can reconnect but must obtain fresh remote consent. The shared engine has no IDE dependency.

ProcessTests and CatalogTests cover coalesced startup, independent sessions, crash, explicit restart, revocation, solution change during startup, invalid inventory and linked backend. InterruptionTests terminates a test-owned Windows PowerShell instance at the second file boundary. The child process handle signaled exit. Only the first reviewed file existed. The owner did not survive to report statuses. The test does not stop Visual Studio. A separate ACL denial test verified failure and unattempted status with the pre-existing sentinel unchanged.

RpcTests uses seven-byte reads, typed IDs, unexpected, repeated and reordered responses, truncation, deadlines, wrong versions and cancellation. ServerProtocolTests covers malformed bodies, unknown methods, frame sizes and protocol negotiation. The shared contract exercises forward-compatible fields. Node tests include failed writes, excessive framing, a silent peer, a successful late mutation and standard error redaction. See [findings](release-defect-register.md) for the remediation and [protocol](json-rpc-protocol.md) for limits.

## Contention and recovery

The prior five contention timeouts occurred under overlapping test load. Inventory validation reads and hashes every required file before launching. Disk and CPU contention are plausible contributors, without attribution to a specific bottleneck. Keep the two-thread runner cap and isolated three-way startup check. Do not infer concurrency from sequential restart samples. The sandboxed VSTest abort after 90 s happened before any test ran. The same tests ran in a normal Windows process. No timeout or test assertion was relaxed.

The short smoke completed three cycles in approximately five seconds. The [performance report](release-performance-report.md) distinguishes adapter-side heap, process working sets and CPU. Each cycle checks zero pending RPCs after unloading both APIs and waits for its own child's exit after revocation. A stopped process releases memory even if it would have grown during prolonged reuse. This run cannot establish stability over a working day.

## Still required

Test two live IDE instances, normal close and forced death of a separately authorized disposable IDE, and actual job-assignment denial under restrictive host policy. Prior live evidence remains in the [advanced host matrix](visual-studio-advanced-customization-validation-matrix.md). Keep the independent active-document check for empty and nonempty selections, including linked and shared views. Repeat with slow filesystems and larger projects. Exercise storage exhaustion on a separate quota-limited volume. An interrupted batch has no automatic recovery or rollback. Inspect files and regenerate into another fresh directory.

The extended test completed 499 cycles in 15 min 1 s. There were no failures, remaining requests or surviving owned children. A post-run process check found no ApiEmmet.Server process. Test runner handles fluctuated, with a higher final median and intervening declines. See the block analysis in the performance report. Neither full adapter run reproduced the startup timeouts.
