# Reviewed filesystem output · Visual Studio 0.5.0

See [13C.3 storage checks](release-storage-validation-report.md) for real denial, junctions, concurrent creation, interruption and remaining disk-exhaustion cases. Keep recovery manual and preserve partial files for review.

13C.2 adds configuration and platform to the project snapshot. A changed configuration can invalidate a review even when the framework and active editor are identical. Inspect the individual results for Unattempted files, close the dialog and review again. See [host evidence](release-host-validation-matrix.md).

The extension creates new files only. Generation returns text. The server has no destination parameter. A template root, loaded API or solution grant never authorizes writing. Use a dedicated folder on a local fixed drive and inspect generated code before adding it to a build.

## Gate

1. Choose schemas or a combined operation and profile, then preview. For a starter, choose a profile, modes, ID and display name. Review the source list and dependencies. A plain operation fragment stays in the editor or clipboard workflow. Incomplete results cannot be written.
2. Enter the full path of an existing output directory. Review folder snapshots the complete ordered names and exact text. The immutable plan binds a catalog instance, its revision and lifetime, the project and view snapshot, root identity and plan kind. Every catalog belongs to one authorization epoch and one server. Pack changes and session settings advance the revision. The plan contains the resulting text itself. There is no alternate file payload at execution.
3. Review every proposed path and conflict. Changing the path clears the plan. Back removes the approval control. There is no per-file exclusion, rename, merge or overwrite. Use a different destination or cancel. Scaffolding requires an empty existing directory. It creates only fixed Dto, Request and Transfer subdirectories as needed.
4. Authorize and create consumes one plan once. A nonblocking writer lock rejects another simultaneous operation. Before creating anything, recheck the entire destination set, session and active project. During execution recheck the root identity, project, cancellation and revision at file boundaries. The custom pack is pinned for the write. The UI thread is used for Visual Studio services. File work runs off it.
5. Output is UTF-8 without BOM, with no formatting, trimming or newline conversion. FileMode.CreateNew and FileShare.None reject existing paths. A file already in progress finishes before cancellation is observed. The report lists created directories and each file as created, possibly partial, failed to create or unattempted. Close requests cancellation while writing. Keep the result for inspection.

## Bounds and recovery

13C.1 InterruptionTests use a disposable folder with denied CreateFiles access and a separate PowerShell owner terminated after its first file. The former reports failed and unattempted paths. The latter leaves one complete file and closes the backend job. A process killed mid-batch cannot provide a final status. See [limitations](release-security-audit.md) before interpreting simulated storage errors.

[OutputPlan](../extensions/visualstudio/src/ApiEmmet.VisualStudio/Backend/OutputPlan.cs) permits 1–256 files totaling at most 4 MiB encoded. Roots are limited to 230 characters and full paths must be shorter than 248. Generated sources are flat .cs names. Scaffold paths use an explicit starter-tree allowlist. Invalid components, Windows devices, case-insensitive collisions, traversal, rooted names, streams, trailing whitespace and unapproved extensions fail closed. The plan rejects a conflict anywhere in the set.

[LocalFile](../extensions/visualstudio/src/ApiEmmet.VisualStudio/Backend/LocalFile.cs) opens directory components with OPEN_REPARSE_POINT and backup semantics, checks attributes and holds handles without delete sharing. The root identity uses volume, file index and creation time. The same checks apply to created child directories. No UNC, reparse points, junctions or symbolic links are accepted. Win32 path operations are not an atomic directory transaction. A same-user actor controlling path mappings, file attributes or the process could still race checks. Use trusted, private, non-synchronized destinations. A path review provides no protection against malicious generated code.

On failure, stop and inspect the exact files and build inclusion. There is no automated rollback or cleanup. A possibly partial file can be empty or truncated. Existing and externally modified files are left alone. Regenerate into another empty directory and compare manually. Process termination may prevent the final report.

## Project boundary

Files may immediately enter an SDK project's default compile glob, or be excluded by custom rules. Check Solution Explorer, the project file's existing rules and Build Action. For traditional projects or excluded files use **Add → Existing Item**, select each reviewed source and verify Compile. Shared, linked and multi-targeted files require deliberate target selection. No project XML edits, package installation, builds or automatic inclusion requests occur. Consider reviewing outside the project first if inclusion could run tooling.

See [the matrix](visual-studio-advanced-customization-validation-matrix.md) for the gate tests, injected failures and host observations.
