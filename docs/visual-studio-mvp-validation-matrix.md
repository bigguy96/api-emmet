# Visual Studio 2026 MVP validation matrix

Historical 0.2.0 evidence. The later [13B.3A live gate](visual-studio-completion-validation-matrix.md) addresses project membership, untitled buffers, multi-selection, projection, read-only and stale-result checks. Preserve the original results below.

Run date 2026-12-28. See the [report](visual-studio-mvp-report.md) for the environment, artifact and measurements. The host observations below used DTE and Windows UI Automation in ApiEmmet13B with HostTest.sln, MvpEditor.cs and disposable fixture copies. There was no independent human walkthrough. Individual host observations are outside the automated test count.

## Requested host sequence

| Steps | Result | Evidence and scope |
| --- | --- | --- |
| 1–4 | Passed | Loaded 0.2.0 into the experimental instance with a saved empty solution and a loose C# document. Backend Status logged Disabled with no child. A second launch verified the Yes action against the exact synthetic solution and the installed process path. The first worker missed the confirmation. Project-system behavior in an actual C# project remains open. |
| 5–7 | Passed | Native picker and explicit aliases dispatch and tree. Courier JSON had 2 endpoints and 2 schemas. Archive YAML had 3 and 3. |
| 8–10 | Passed | Search for fetch selected GET /dispatches/{tracking_id} with authentication details. DispatchRecord inspection returned properties. Also located getParcel748 in a 1,002-operation catalog. |
| 11–15 | Passed | Selected csharp-net10. Ran Tools.ExpandAbbreviation from caret, then with exact selection on the final build. Preview showed FetchDispatchAsync. Insertion produced HttpClient source. DTE Edit.Undo restored the full buffer including indentation, trailing text and Unicode. First case had mixed endings, second had CRLF. |
| 16–17 | Passed for schema workflow | DispatchRecord preview reported companions, disabled Insert and confirmed Copy source. Clipboard contents were not read back. Endpoint dependency RPC and combined generation passed headless. Dedicated dependency menu path awaits live confirmation. |
| 18–20 | Passed | Selected csharp-net472 and expanded again. Preview contained Newtonsoft.Json 13.0.4. |
| 21–23 | Passed | Reload succeeded at revision 3. Truncating the same disposable file to malformed JSON produced a rejection. Listing retained the prior revision, timestamp and counts with failure status. Unloaded tree and verified its absence. |
| 24 | Headless pass, live partial | Identity tests reject stale snapshots, views, buffers, caret and selection. The attempted DTE movement while modal did not demonstrate a changed caret. Closing preview left the buffer intact. |
| 25–26 | Passed | Restart removed PID 21900 and started 15884. List disabled, Load enabled. No source restored. |
| 27–28 | Passed for interruption and containment | Acquired the synthetic solution before showing the modal. Requested close 3 ms after invoking large Reload. Close returned at 249 ms. IsOpen was false, the server disappeared and disk source retained the abbreviation. Activity log recorded Revoked then ForcedStop. Exact RPC commit timing is unknown. Controlled pending requests independently verify epoch cancellation. |
| 29–30 | Passed | Quit the first IDE normally with active backend 15884 and verified both gone. The second launch closed after the interruption with no open solution or documents. |

The first launch covered both profiles, multiple files, browsing and restart. After adding reference identity tests, a visible-view guard and disabling form edits during exclusive requests, the final deployment repeated consent, load, profile, explicit selection, insertion and Undo, then exercised large browsing, preview and interruption. No hive reset or primary deployment occurred.

## Automated checks

| Area | Outcome | Scope |
| --- | --- | --- |
| Root build and tests | 168 passed | Includes shared protocol and generation tests. No project changes outside the Visual Studio adapter. |
| TypeScript, ESLint and Node | 27 passed | Existing VS Code tests including the shared fixtures and separate public compatibility case. No remote VS adapter capability enabled. |
| Visual Studio | 42 passed | 25 original cases plus 17 new cases. The staged backend is required. |
| CatalogTests and ProcessTests | Passed | Denial before RPC, read allowlist, duplicate race, traversal, size bound, junction, invalid reload, missing/replaced file, YAML and Swagger, process exit, restart, switch, revoke and close. Pending tests combine a real session lifetime and deliberately stalled transport. |
| RpcTests | Passed | Typed IDs, unsupported protocol, remote flag, malformed frames, limits, cancellation, late replies, disconnect and fixed error messages. |
| DiscoveryTests and EditorTests | Passed | Filtering, pagination, inspection, settings revision, diagnostic redaction, inert markup, range detection, formatting, stale context, unsafe generated names and companion gating. |
| GenerationTests | Passed | Both targets, inline, service, combined and DTO output, endpoint dependencies, recursion, unsupported recursive arrays, transfer refusal, ambiguous and unknown operations. |
| Independent consumers | Passed | 14 build targets and two loopback GetLocations executions. These are separate from the 237 counted cases. |
| Archive verification | Passed | 300 entries. Shell allowlist, path and staged hash checks, registration, target, packs, notices and selected sensitive patterns. |

## Outstanding manual and fault-injection checks

Use only a disposable authorized hive and the [guide](visual-studio-user-guide.md). Stop on any unexpected write, grant or surviving child.

1. Open a disposable C# project. In a new untitled C# buffer, type a qualified method with Unicode neighbors. Test Tools, editor context menu, search and an assigned shortcut. Check exact Undo and that the buffer remains unsaved. Repeat with a read-only span, multiple selections, virtual space and a projection view. Expect no automatic edit in unsupported views.
2. With a debugger attached to the experimental process, pause after a generation reply and before insertion. Use a test editor driver to change the original caret, reverse a selection, edit the buffer, switch frames or close the document, one per run. Resume and confirm no edit on either view. Modal focus can prevent ordinary DTE switches. Repeat during a delayed solution switch.
3. Start a search, type a second query before the first completes and close the dialog. Verify no late UI update or exception. Repeat with unload from a controlled harness. Try the endpoint dependency command directly, review every preview file and confirm an unsupported schema cannot be inserted.
4. Test a file symbolic link on a machine where creation is permitted, an oversized file, invalid encoding and a live junction swap. Check that failed file grants cause no backend load. Junction rejection and a reduced size threshold were tested here. No machine policy was changed.
5. Check accessibility, high contrast, keyboard navigation, clean installation and removal under the later distribution plan. No performance percentile, general sandbox, signing or clean-machine claim is made.
