# Visual Studio completion architecture · 0.3.0

## Ownership

The traditional VSSDK package and the C# MEF component share one assembly. The VSIX registers both assets. [ApiEmmetPackage](../extensions/visualstudio/src/ApiEmmet.VisualStudio/ApiEmmetPackage.cs) obtains the shared CompletionAccess export after initialization and attaches the existing Session and classic DialogPage. Disposal detaches it. MEF composition and typing cannot start a process, enable a solution or load a file. Completion requires a live catalog, loaded aliases, generation profiles, template packs and template context version 1. Authorization revocation, restart or a solution change retires the catalog.

[CompletionSource](../extensions/visualstudio/src/ApiEmmet.VisualStudio/CompletionSource.cs) exports a provider for editable C# views and stores a single source on each view. Its second export creates the segment commit guard. Only items carrying the source's private metadata are eligible. No native C# provider is replaced.

## Editor and request lifecycle

1. The IDE calls InitializeCompletion on the UI thread. Recognition checks the trigger, direct single selection, writable buffer, caret, line and snapshot. The span covers only the current segment after the last colon. A nonempty selection, non-whitespace text before the prefix, token continuation after the caret, generated filename convention, projection, virtual space, line over 1,024 characters, prefix over 512 or document over 262,144 UTF-16 units disables participation.
2. Ordinary typing requires the user to enable automatic suggestions. The editor's own insertion, deletion and backspace triggers suffice on the verified host. There is no separate key handler. Native invocation remains available when automatic mode is off. The host may decide when to start or dismiss a session.
3. GetCompletionContextAsync takes the captured request on the UI thread. Each new candidate supersedes the previous sequence. Focus loss and closure invalidate it. The in-flight operation observes editor changes, native dismissal, caller cancellation, catalog lifetime and a 1,800 ms timeout. Event handlers are removed in finally. The provider releases its pending snapshot once the request starts.
4. After 45 ms debounce, [Suggestions](../extensions/visualstudio/src/ApiEmmet.VisualStudio/Backend/Suggestions.cs) parses the bounded immutable snapshot locally with Roslyn. The prefix must start on an identifier token outside interpolated strings. Disabled text, comments, literals and auto-generated markers are excluded. No editor text beyond the abbreviation fields leaves the IDE. Roslyn is a build-time reference. Runtime assemblies come from Visual Studio.
5. The catalog checks its revision before and after reads. The existing semaphore allows four simultaneous reads and the RPC reader retains the bounded frame and late-ID protections. The source returns at most 40 items and checks the view, snapshot, applicable span, revision, catalog identity and request sequence again before publishing. Failures return no API Emmet items. A late response never calls OpenOrUpdate.
6. Native filtering can extend or shorten the tail after publication. At commit, only successive single-character changes confined to that same segment can qualify, up to 160 version steps. The prefix, candidate text, view, buffer, span, current settings and catalog must still match. Other changes cancel the API Emmet commit. Native selection and undo handle a valid segment. Completion cannot generate source.

## Protocol use

| Stage | Existing source |
| --- | --- |
| First field | Granted aliases and supported HTTP verbs with matches |
| Alias | Up to ten endpoint/search calls with limit 1, plus schema availability for DTO mode |
| Operation or route | abbreviation/suggest with limit 20. The server supplies the resolved selector and endpoint identity. With several catalogs loaded, unqualified selectors also pass abbreviation/validate to avoid ambiguous matches. |
| Schema | schema/list or schema/search, first 20 matching rows |
| Template | profile/list, template/list and abbreviation/validate for the exact selector |
| DTO mode or combined suffix | Server validation of model or with-dtos using existing grammar |

The adapter filters by typed prefix without building another endpoint index. Names longer than 160 UTF-16 units, embedded delimiters, control and formatting characters, unbalanced routes and unsupported punctuation cannot become insertion text. Descriptions are plain strings limited to 240 units with control, whitespace and directional formatting normalized. No markup interpretation, external resource fetch, custom pack discovery, telemetry or cache is involved. Results may omit unusual valid identifiers. Browse and explicit expansion remain available.

## Why generation stays explicit

The installed 17.14.249 SDK exposes the [asynchronous source callbacks](https://learn.microsoft.com/en-us/dotnet/api/microsoft.visualstudio.language.intellisense.asynccompletion.iasynccompletionsource?view=visualstudiosdk-2022) and [synchronous commit contract](https://learn.microsoft.com/en-us/dotnet/api/microsoft.visualstudio.language.intellisense.asynccompletion.iasynccompletioncommitmanager?view=visualstudiosdk-2022). The test driver used real broker sessions, ItemsUpdated, selection operations and Commit. TryCommit has no asynchronous generation result or independent proof that the user intended to generate code. The guard declares no commit characters and returns Unhandled on valid native commits. It never starts generation, including for hard selections. Soft selection is requested, while Visual Studio can choose a matching item during filtering.

Bind Tools.ExpandAbbreviation for a separate explicit gesture. The existing modal preview and EditorTarget provide their own context capture, cancellation, final validation and one edit transaction. Undo of generation returns to the completed abbreviation. Previous native segment commits have their own editor undo history. There is no preference that bypasses review. See [host evidence](visual-studio-completion-validation-matrix.md).
