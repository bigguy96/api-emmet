# Backend lifecycle

> In 0.2.0 Session owns one Catalog per handshake. A new epoch discards aliases, file grants, defaults and pending reads. An uncertain mutation retires its owner. Restart requires explicit reselection because v1 records file paths. See [MVP evidence](visual-studio-mvp-report.md).

## Prompt 13B.1 · Windows x64 foundation

[Session](../extensions/visualstudio/src/ApiEmmet.VisualStudio/Backend/Session.cs) invalidates the epoch on context changes and restart. The child is associated atomically through PROC_THREAD_ATTRIBUTE_JOB_LIST during CreateProcessW, replacing the earlier suspended-process proposal. A separate handle list limits inheritance. Terminating the disposable experimental host stopped its child. See [transport details](visual-studio-rpc-client.md).

The original 13A assessment follows.

## Proposed ownership

One owner per devenv process, at most one child per active solution epoch. A new solution receives a new epoch even at the same path. Loose documents require an explicit temporary session with separate consent. Do not share catalogs across instances. A persistent instance-wide catalog risks cross-solution disclosure. Per-command startup discards indexes and adds hundreds of milliseconds.

```mermaid
stateDiagram-v2
 [*] --> Idle
 Idle --> Starting: trusted explicit action
 Starting --> Ready: v1 identity and limits verified
 Starting --> Faulted: timeout or mismatch
 Ready --> Ready: paged reads and serialized writes
 Ready --> Draining: close, revoke, remote policy change or restart
 Ready --> Faulted: EOF, invalid frame or uncertain write
 Faulted --> Draining: fail pending calls
 Draining --> Idle: shutdown, close pipes and reap
 Idle --> [*]: IDE exit
```

- A shared asynchronous start task deduplicates callers. A single waiting caller may cancel without killing another caller's startup. Resolve the installed backend under [package rules](visual-studio-packaging-design.md). Use an absolute executable, fixed arguments and installation working directory, no shell, no inherited console or project-controlled environment overrides. Redirect all three streams. Drain stderr independently into a bounded, redacted channel.
- Verify package inventory before launch. Initialize with protocolVersion 1, require ApiEmmet.Server, exact protocol and remote policy. The protocol exposes no product build number. Check package identity locally and capability flags separately. Dispose on mismatch. No TCP listener.
- One framed writer, one continuous reader, unique IDs per child. Match out-of-order replies using epoch and ID. Serialize catalog changes, invalidate affected revision caches after success and discard all pending work on epoch change. An ordinary failed reload preserves the last good revision. Cache template metadata by epoch and approved roots until invalidated. Never cache credentials.
- Cancel via the [wire contract](json-rpc-protocol.md#shared-v1-contract-cases). Expire reads locally even if the server continues. Retire on malformed output, oversized frame, uncertain mutation or loss of process. Fail all waiters once. Offer explicit restart and at most one user-initiated reconnect after failure with a short backoff. Restore still-authorized local aliases. Require fresh remote consent. Never replay generation edits or writes.
- On solution close or package disposal stop accepting work, detach listeners, increment epoch, cancel pending operations, request shutdown, await acknowledgement and exit off the UI thread. Close stdin, wait briefly, then terminate only the owned child if needed. On unexpected host death EOF is the existing fallback. Use a non-inherited Windows job handle with kill-on-close and verify assignment before resuming a suspended child. Handle nested job restrictions by aborting launch and cleaning up that child. Verify on supported hosts before shipping. Never kill by executable name.

Host integration candidates are [IVsSolutionEvents](https://learn.microsoft.com/en-us/dotnet/api/microsoft.visualstudio.shell.interop.ivssolutionevents?view=visualstudiosdk-2022) and [Windows Job Objects](https://learn.microsoft.com/en-us/windows/desktop/ProcThread/job-objects). Advise once on activation and unadvise on disposal. Test rapid close and reopen, IDE termination and denied job assignment on Windows.

## Proposed responsiveness budgets

The [12E measurements](performance-baseline.md) cover local Debug RPC and a completion model. They exclude Visual Studio. The repeat warm restart median was 317 ms, transit search p95 35 ms, completion p95 12 ms, service p95 7 ms and batch p95 173 ms. No Visual Studio timings have been collected.

| Operation | Proposed warm p95 to visible result | Hard client deadline |
| --- | ---: | ---: |
| First initialization on demand | 1.5 s cold | 10 s |
| Completion including debounce | 150 ms | 350 ms |
| Endpoint or schema search | 250 ms | 2 s |
| Single expansion | 500 ms | 5 s |
| Single DTO or dependencies | 1 s | 10 s |
| Batch DTO preview | 3 s | 30 s |
| UI cancellation feedback | 50 ms | Stop accepting edits immediately |
| Shutdown | 1.5 s | 2 s plus 750 ms exit grace |

Debounce completion 60 ms and search 120 ms. One outstanding query per view and kind, replace queued obsolete queries. Four reads maximum per child, one generation at a time, one serialized mutation lane. Bound the waiting queue to 16 and report busy rather than dropping explicit user commands. Cache aliases, profile descriptors and template lists per epoch. Do not scan projects or reparse files per keystroke. Use 20 suggestions and pages of 50. Report progress after 400 ms for explicit commands. Allow 30 s for loads while respecting the server HTTP timeout.

Check encoded requests against advertised size. Propose 4096-byte headers and a 16 MiB absolute client response ceiling before allocation. Validate even with a library transport. Stop the peer on overflow, offer smaller dependency scopes and log only size. The limit can reject valid large escaped output. Measure serialized sizes before raising it. Keep preview buffers bounded and release on close. Record separate timers for queue, RPC round trip, UI scheduling and paint. RPC time includes serialization and transport. Avoid claiming pure server time without instrumentation.
