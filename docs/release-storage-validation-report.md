# Storage validation · Windows NTFS

| Exercise | Observation |
|---|---|
| Real ACL denial | InterruptionTests denied CreateFiles in a disposable directory. First failed, second unattempted, original unchanged. Test restored ACL. |
| Junction and replacement | Real junction supplied to RejectJunction. Adapter refused a linked backend. Code installed writer rejected a substituted folder. VS output checks revalidate destination and session. |
| Concurrent creation and cancellation | OutputTests preserved competing Y.cs, reported created, failed and unattempted entries, and left Z.cs absent. Cancellation retained M.cs and omitted N.cs. |
| Read-only and exclusive lock | D2 compiled Code writer with approved conflicts wrote A.cs then reported a write failure for read-only B.cs and separately B.cs held with FileShare.None. B remained intact, C absent. Repeated in ordinary user context. Code reports an aggregate error. |
| Abrupt interruption | Killed only the disposable test owner between files. Its backend exited, one completed file remained. No final report expected from a dead owner. |
| Installation copy | Read-only file attributes on 334 extracted Code files. Template discovery worked and every path/hash was unchanged. Longest path 234 characters. Directory ACL was writable. |

VS creates new files only. Code requires explicit overwrite approval and checks identity and trust. The installed Code test supplies conflict decisions programmatically. Neither workflow guarantees rollback. A partial file may remain after a write error. Inspect destination and source control, preserve unrelated work, compare completed files with preview and retry only missing work in a fresh private directory.

File symlink creation required unavailable privileges. No quota volume or isolated VHD was available. Actual ENOSPC, mid-file media failure, symlink behavior and a read-only installation directory ACL remain open. Prior controlled failure evidence is limited to [earlier validation](release-validation-report.md) and [filesystem design](visual-studio-filesystem-safety.md). No drive filling, policy changes or forced host termination.
