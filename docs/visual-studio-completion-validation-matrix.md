# Visual Studio completion validation matrix

2026-12-28 · Windows x64 · ApiEmmet13B only. The [report](visual-studio-completion-report.md) covers scope and readiness. All host evidence is automated. No human keyboard walkthrough was performed. The harness used a real SDK C# project, synthetic buffers, the native broker, DTE, editor commands and Windows UI Automation. No test code is compiled into the production VSIX.

## Mandatory gate before completion-driven edits

| Case | Evidence | Result |
| --- | --- | --- |
| Project ownership | The initial solution also showed Miscellaneous Files. The corrected harness checked FindProjectItem and the exact Gate.csproj path in a standard SDK-generated solution. | Passed |
| Existing command | Selected the abbreviation, opened production preview, inserted and ran Edit.Undo. The exact buffer returned. | Passed |
| Controlled delay | The separate probe obtained an actual generated result and held it before calling the original EditorTarget.Insert. It changed the caret, selection, buffer and active document in separate cases, then closed the original view in another case. Both observed snapshots stayed unchanged by rejected edits. | Passed |
| Views | Two documents, two views over one buffer, a projection created with the editor factory, real read-only region, virtual space and multiple selections. Unsupported cases refused capture or validation. | Passed for tested constructions |
| Project and untitled document | The driver checked leading and trailing content, Unicode, CRLF, HttpClient source and exact one-step Undo. The untitled C# document remained unsaved. | Passed |
| Restart and switch | Restart invalidated a held result. Opening Switch.sln revoked authorization and a stale insert was rejected. This used a controlled hold after generation, not a wire-level pause. | Passed |

The original gate used the 0.2.0 modal editing path. This path did not change in 0.3.0. Test code is in [Gate.cs](../extensions/visualstudio/tests/Host/Gate.cs). The [reproduction checklist](visual-studio-manual-test-checklist.md) covers the live driver.

## Native workflow

| Prompt steps | Host observations | Result |
| --- | --- | --- |
| 1–4 | Confirmed disabled status and no child before consent. Matched the synthetic solution in the prompt, authorized, then loaded Courier JSON and Archive YAML through the picker. | Passed |
| 5–12 | Native ItemsUpdated reported the production source. Selecting dispatch, GET, fetch_dispatch and csharp-service in the respective contexts committed the exact active segment. Partial aliases, operation prefixes, routes, unqualified selectors and with-dtos also committed correctly. | Passed by broker, separate contexts |
| 5, 7, 9 | The driver temporarily set the automatic preference and sent TYPECHAR for colons. The host returned API Emmet items. Rapid typing with backspace preserved the expected text. A full physical keystroke sequence remains manual. | Passed by command routing |
| 13–16 | Tools.ExpandAbbreviation showed preview for a completed abbreviation. Generation replacement and exact Undo passed the pre-completion gate. Direct generation was never enabled. | Preview passed, direct unsupported |
| 17–18 | DTO schema and model segments committed. Legacy method and DTO previews showed Newtonsoft.Json. Companion output disabled Insert and allowed Copy. | Passed in separate checks |
| 19 | Roslyn returned public, localValue, Length, WriteLine and for. The initial class-body Console test used an invalid expression context. WriteLine passed in a method. The signature broker check at 750 ms was negative. Edit.ParameterInfo in a valid method subsequently opened the Signature Help popup with 20 overloads. | Explicit signature help passed, automatic timing unverified |
| 20–21 | The native TAB command indented a blank line. Edit.InsertSnippet opened Visual Studio's snippet picker. No physical keys or completed snippet body were recorded. | Indentation passed, snippet expansion manual |
| 22–24 | Dismissing during debounce left no reopened session. After rapid commands and backspace, the session was inactive after conditional CANCEL. This does not prove physical Escape behavior. | Passed for automated dismissal |
| 25–27 | Opening Other.cs during debounce dismissed the prior session without editing the original. Changing the buffer suppressed the obsolete response. Closing the original view after generation passed the separate gate. | Passed |
| 28–30 | Held selected items across reload, unload and restart. Attempts to commit left the exact snapshot unchanged each time. The subsequent query after reload returned items. | Passed |
| 31–32 | Switching solutions revoked the grant. IDE quit with active owned children 19728 and 8980 on separate runs. In each case host and child disappeared. | Passed |

The initial native driver exercised alias through template and schema through mode. The follow-up [driver](../extensions/visualstudio/tests/Host/Native.cs) focuses on partial fields, option changes, response races, signature help and invalidation. Native selections used SelectCompletionItem and Commit with a Tab character. Neither this call nor an editor command is a physical keypress. No Tab-to-code or Enter-to-code binding exists.

## Automated evidence

| Area | Result |
| --- | --- |
| Solution | 168 tests passed including shared JSON-RPC checks |
| VS Code | TypeScript and ESLint passed, 27 tests passed including the existing separate HTTPS compatibility case |
| Visual Studio | 75 tests passed including the 42 foundation and MVP cases |
| Scope and security | Real and fake transports cover authorization, malformed frames, deadlines, late replies, reverse ordering, cancellation, session replacement, duplicate selectors and metadata limits. Tests include markup, control characters, directional formatting, Unicode separators, long strings and unsafe delimiters. A real synthetic OpenAPI summary reached plain description text without becoming insertion text. |
| Generated source | Six independent consumers compiled. GET plus models, POST plus models and DTOs matched the explicit workflow for both profiles. No generated application was executed in this phase. |
| Deployment | Host loaded the installed package and owned backend from 0.3.0. The original experimental probe was restored after testing and its DLL hash compared with its original project output. |
| Outstanding | Physical keyboard mappings, full snippet expansion, automatic signature timing, other third-party completion providers, assistive technology and clean-machine installation. Use the [manual checklist](visual-studio-manual-test-checklist.md). |
