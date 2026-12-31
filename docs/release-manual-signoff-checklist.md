# Maintainer sign-off for 13C.2

Use Visual Studio Community 2026 18.13.2 x64, ApiEmmet13B only, API Emmet 0.5.0 from the [host report](release-host-validation-report.md). Match the hash. Use a new disposable local .NET 10 C# solution, two saved .cs files, no unsaved work and a private empty output folder. Leave remote loading off. Avoid the probe's demo alias. Use a physical keyboard and record mappings if different. Mark each row Pass, Fail or Not Tested. Include build, display scale, input device and assistive software in observations.

## Essential session · 15–20 minutes

| Minutes | Actions | Expected | Status | Observations |
|---|---|---|---|---|
| 2 | Open Tools → API Emmet → Backend Status. Type `api:` on a blank line and press Ctrl+Space. Decline Enable API Emmet for Current Solution once, then accept after checking the path. | Disabled until accepted, then Ready. No unsolicited authorization or suggestions. | Not Tested | |
| 2 | Load Specification. Pick tests/ApiEmmet.UnitTests/Fixtures/Compatibility/courier.json, enter dispatch, review the path and authorize. Browse Endpoints and search fetch_dispatch. | The file, alias and GET route are identifiable. Details can be read and scrolled. | Not Tested | |
| 3 | With automatic suggestions off, type `api:di`, invoke List Members, select dispatch using arrows and Tab. Type each colon, choose GET with Enter, then fetch_dispatch and csharp-service. Try Backspace, Escape and Ctrl+Space midway. | Each acceptance affects one segment. Escape dismisses, typing and punctuation work, no source appears. | Not Tested | |
| 3 | Use Expand Abbreviation. Tab and Shift+Tab through Configure, check net10, Preview, Back, Preview, Insert. Undo once and Redo, then Undo. | Visible focus, same operation and dependencies, exact replacement and reversal, adjacent text unchanged, no save. | Not Tested | |
| 3 | Enable automatic suggestions via Tools → Options → API Emmet → Completion. Type `api:dispatch:get:`. Cancel. In a method type `System.Console.WriteLine(`, invoke Parameter Info, then try a local variable, member and keyword. | Suggestions arrive after the colon. Normal Roslyn lists, automatic and explicit help, indentation and Enter work. | Not Tested | |
| 2 | In a method insert the built-in for snippet through Insert Snippet. Navigate fields with Tab and Shift+Tab, finish and format. Invoke Quick Actions on a deliberate typo. Restore the automatic option. | Snippet navigation stays native. Formatting and Quick Actions work. | Not Tested | |
| 3 | Browse Schemas, select DispatchRecord, Generate DTO, Preview. Review folder and every path, cancel. Repeat, approve once and review again. Close solution. | No files on cancellation. Approved files match source, conflicts prevent a second write, backend exits. | Not Tested | |

## Extended accessibility and recovery session

Use the same experimental solution and hash. Record results separately for each theme and assistive technology. Restore prior display settings.

| Actions | Expected | Status | Observations |
|---|---|---|---|
| With a screen reader, repeat Load, Browse, Configure, Preview, Review folder, pack selection and scaffold. Navigate backwards and forwards. Trigger a blank alias error. | Names, selected values, source, status, errors and recovery are spoken. Focus stays visible and Escape cancels without approval. | Not Tested | |
| Repeat in light, dark and high contrast, with larger text and 150–200% scaling. Narrow the window, use long paths, large previews and long descriptions. | Paths and actions remain reachable and readable. Warnings need no color interpretation. | Not Tested | |
| Try strings, XML comments, inactive code, generated and non-C# files. Repeat with an already authorized competing provider if available. | No inappropriate API list or disrupted commands. | Not Tested | |
| In a mixed solution change Debug to Release during review via a second test controller. Repeat by changing documents with no selection. Reopen and approve unchanged. | Changed context creates nothing. Unchanged creates only reviewed files. Check Build Action before compiling. | Not Tested | |
| Use Restart Backend, reload the fixture, close and reopen. | Restart clears the catalog. Reopen requires fresh authorization. | Not Tested | |

## VS Code confirmation session

Use VS Code 1.151.1 x64, API Emmet 0.1.0, an isolated profile, isolated extensions directory and a disposable trusted workspace containing Courier.

| Actions | Expected | Status | Observations |
|---|---|---|---|
| Invoke Generate All DTOs. Review and export to a new folder. Repeat, decline replacement, compare bytes, then explicitly confirm replacement of disposable files. | Only confirmed conflicts change. Directory replacement invalidates the approval. | Not Tested | |
| Test the configured expansion shortcut and Tab on an abbreviation, then Tab on ordinary text. Switch workspace and open another isolated window. | Existing gestures and indentation work. Trusted state and catalogs do not carry into an untrusted workspace. | Not Tested | |

Record tester and date locally. Report failures with synthetic steps and sanitized diagnostics. A completed checklist alone does not authorize distribution.
