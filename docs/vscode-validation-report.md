
# API Emmet VS Code validation report

## Executive summary

Reviewed the extension at `79b9017` against the repository instructions, implementation plan, backend protocol, and Core validation evidence. The review followed the request from the editor through the TypeScript client, the .NET server catalog, and the existing Core parser, resolver, and generator. The live integration test retrieved the document produced by an isolated SampleApi instance. It found **27 operations**, cross-checked every operation ID with the CLI, inspected every endpoint over stdio, and generated **54 outputs** using both templates. The .NET suite retains the Roslyn compilation and live HTTP contract checks.

This phase hardens editor edits and backend recovery. It preserves the existing client–server contract and generator. The test matrix distinguishes native VS Code API coverage from physical input and GUI actions that still need manual verification.

## Build and dependency validation

| Check | Result |
| --- | --- |
| `dotnet build ApiEmmet.sln` | Pass. Zero warnings and errors. |
| `dotnet test ApiEmmet.sln` | Pass. 109 passed, zero failures and skips. |
| `npm ci` from the checked-in lockfile | Pass. Used Node.js 24.23.0 and npm 11.21.3. |
| TypeScript compilation and ESLint | Pass. The extension retains its declared VS Code 1.96 minimum. Desktop validation used VS Code 1.149.0. |
| Node extension suite | Pass. 17 passed with the approved remote URL enabled, zero failures and skips. |
| Trusted VS Code Development Host | Pass. Actual VS Code completion and edit APIs ran against the live SampleApi capture. |
| Restricted VS Code Development Host | Pass. API Emmet completion was unavailable and explicit expansion left the original buffer unchanged. |
| `npm audit` and NuGet direct and transitive vulnerability scan | Pass. The registry feeds reported zero known vulnerable resolved packages. The lockfile and .NET package versions are unchanged. |

The default Node suite skips the public HTTPS case unless `API_EMMET_TEST_REMOTE_URL` is set explicitly. SampleApi was tested over loopback HTTP because the local development HTTPS certificate was untrusted. The approved HTTPS run used the public [Swagger Petstore OpenAPI document](https://petstore3.swagger.io/api/v3/openapi.json). All SampleApi inputs and generated code stayed on the validation machine.

An initial trusted-host run failed its Undo assertion. Focusing the source editor before invoking Undo and waiting for the document update made the rerun pass with a single Undo command. There were no failed tests in the final automated runs.

## Integration coverage

| Area | Result | Evidence |
| --- | --- | --- |
| Startup, negotiated version, and framing | Pass | The real .NET process accepted the version 1 handshake through `vscode-jsonrpc`. The suite also tests cancellation notifications and framed transport failures. |
| Local JSON and YAML | Pass | JSON comes from the live SampleApi endpoint. A separate YAML fixture tests load, disk changes, reload, and recovery. |
| Multiple specs, caching, reload, and unload | Pass | Case-insensitive aliases resolve through Core. A corrupt replacement file gives parse diagnostics while the cached 27-operation snapshot stays available. A corrected file reloads with the same process. Multiple aliases exercise ambiguity, and unload removes an alias. |
| Explicit remote authorization | Pass at client and transport level | The real HTTPS run denied a request before opt-in, loaded only after approval, asked again for reload, and cleared remote registrations on restart. The desktop consent dialog remains a manual check. |
| Browse, search, and inspect | Pass at protocol level | All 27 samples were listed, an operation ID fragment was searched, and 27 inspections ran concurrently. QuickPick navigation remains a manual check. |
| Template discovery, valid and invalid abbreviations, and expansion | Pass | Both installed templates produced text for all 27 operations. Two aliases containing the same operation produced ambiguity. The server rejected an unknown method and a traversal-style template name. |
| Missing executable, process termination, stale registrations, and shutdown | Pass | A missing path fails before spawn. The test terminates a real child, reconnects, and restores local aliases. A missing manual file can be retried after it reappears. Session disposal verifies that the child PID has exited. |
| Timeout, cancellation, and malformed responses | Pass | Controlled stdio peers exercise late cancellation, uncertain writes, and malformed JSON. A malformed stream is closed and its child reaped. An in-flight real server request can be canceled and other requests remain usable. |
| Spaces in workspace paths | Pass | The live session and temporary desktop workspace both use paths with spaces. |
| Unsupported generation | Pass in automated backend tests | Server tests assert unsupported metadata and structured diagnostics. Endpoint QuickPick presentation remains a manual check. |

## Editor coverage

| Area | Result | Evidence |
| --- | --- | --- |
| Progressive completions and ranges | Pass in VS Code | The native completion API returned alias, method, partial operation ID, and template choices. The test checked the exact replacement range. |
| Suggestion acceptance and ordinary Tab | Pass via VS Code commands | The actual suggestions widget accepted the service-template item through `acceptSelectedSuggestion`, and VS Code’s `tab` command inserted whitespace in ordinary C# text. Physical Tab remains unverified. |
| IntelliSense coexistence | Pass with a second provider | The native test registered an independent C# provider and checked that both results appeared. Microsoft C# language-server compatibility remains manual. |
| Expansion, indentation, and Undo | Pass in VS Code | Inline completion and Command Palette expansion preserved the surrounding line and indented the generated block. One Undo restored the original text. Service-template expansion passed through the suggestions widget. |
| Stale expansion | Pass in VS Code | A delayed result arrived after switching away and back. A separate run changed the document while a request was pending. Both were canceled and left the abbreviation and other buffer alone. |
| Physical shortcuts, QuickPick preview and cancellation, HTTPS approval dialog | Manual verification pending | Windows automation could see the original VS Code window but could not target the isolated test window. The automated results above cover the editor commands and direct protocol workflows. |

## Defects and remediation

| ID | Severity | Finding and status |
| --- | --- | --- |
| VSC-01 | High | **Fixed.** Adjacent C# operators could be included in the completion replacement span. An editor or cursor could also change away and back during expansion. The scanner stops at common operator delimiters, and expansion cancels when the original editor, cursor, or document changes. The original selection, version, and range text are checked before editing. |
| VSC-02 | High | **Fixed.** Canceling a catalog mutation could discard a successful backend result and leave the editor catalog out of sync. Catalog writes now wait for the server's outcome within the deadline. A write that times out retires the process so the next request starts with known state. |
| VSC-03 | Medium | **Fixed.** A malformed backend stream could leave a process considered usable. Transport failures now disconnect and reap the child. The regression test also sends a synthetic marker to stderr and verifies it stays out of the extension log. |
| VSC-04 | Medium | **Fixed.** Manual local registrations could disappear when a file was temporarily unavailable during recovery. The session retains those registrations independently of the live catalog and retries them on reload. |
| VSC-05 | Medium | **Fixed.** A missing DLL could surface as a generic failure after launch. The client checks the file first and reports how to restore it. The executable path also rejects mixed-separator network roots. |
| VSC-06 | Low | **Fixed.** Multiple template choices caused repeated suggestion calls for the same endpoint query. Template variants now reuse a single suggestion response per selector interpretation. Concurrent first use also shares one template catalog request. |

## Performance

Measurements use the Debug backend, live SampleApi JSON, loopback HTTP for the capture, and Node’s monotonic clock for client round trips. Cold starts are fresh processes in a warm OS environment. Warm measurements include stdio framing, JSON parsing, and the applicable TypeScript or backend work. They exclude UI rendering and network requests. Working set is the backend’s process RSS as reported by the operating system.

| Measurement | Result |
| --- | --- |
| Cold backend startup, including protocol initialization | 571 ms median across three starts, 471–1,029 ms range |
| Load and normalize the 27-operation local specification | 297 ms median, 235–333 ms range |
| Cached endpoint search | 0.75 ms median, 3.93 ms p95 |
| Autocomplete for a partial operation ID | 1.11 ms median, 3.43 ms p95 |
| Generate `csharp-inline` for `GetAlertSeverities` | 3.63 ms median, 14.04 ms p95 |
| Backend working set | 32.0 MiB median after initialization, 49.6 MiB after load and the warm requests |

Each trial ran 30 warm searches, 30 autocomplete calls, and 30 expansions. The displayed warm values are the medians of the three per-trial statistics. The benchmark does not time the VS Code suggestions widget or the native keyboard event path. The three raw logs are in the local ignored `artifacts/vscode-validation/` directory. To reproduce, build the workspace, set `API_EMMET_MEASURE=1`, and run the following from the repository root.

~~~sh
node --test --test-name-pattern "real SampleApi" extensions/vscode/out/test/live.test.js
~~~

An unchanged spec is parsed once and searched from the backend’s in-memory catalog. Search, completion, and expansion reused the same process in the live run. The first approved HTTPS load in a local-only process requires one deliberate restart because opt-in is a startup flag. Recovery, that transition, and explicit restart reparse local registrations. Explicit reload reparses the affected sources.

## Security assessment

- The extension gates commands and completion behind Workspace Trust and ignores workspace values for the executable setting. It starts a local path with an argument vector and `shell: false`.
- HTTPS opt-in is process-wide and each load or reload requires a user decision. The server rejects redirects, user information, queries, and fragments. Remote entries require renewed approval after recovery. Use a trusted destination. [Server loading policy](server-architecture.md)
- The client keeps raw backend stderr, paths, URLs, specification content, and generated code out of the output log. The existing .NET regression verifies redaction in structured diagnostics. The new transport test verifies the client does not echo free-form stderr.
- Template names come from the backend catalog. Server and Core reject traversal and unsupported template paths. Editor actions display and insert text. They do not execute the generated code.
- The validation harness used loopback for SampleApi. Its external requests were the approved public HTTPS specification and package audit feeds. This assessment includes code-path review and controlled requests. It does not include a packet capture.

## Manual verification

1. From the repository root, install with `npm --prefix extensions/vscode ci` and press **F5**. Start SampleApi in another terminal with `dotnet run --project samples/SampleApi --launch-profile http` and save the JSON from [the live OpenAPI route](http://localhost:5253/openapi/v1.json). Load that file as `weather`.
2. In an editable C# file, use `api:weather:GET:GetAlertSeverities:csharp-inline` and `api:weather:GET:GetAlertSeverities:csharp-service`. Check physical **Tab** in the suggestions widget and in ordinary C# text. Check **Ctrl+Alt+E** or **Cmd+Alt+E** with the suggestions widget closed. Enable the Microsoft C# extension and confirm standard suggestions still appear outside the API Emmet abbreviation.
3. Use **Browse Endpoints** to search for `severities`. Inspect the endpoint, select each template, and open the code preview. Cancel one preview and check that the original file is unchanged. Confirm another insertion, then undo it once.
4. Load a trusted HTTPS specification. Decline the first confirmation and approve a second attempt. Reload and observe the new prompt. Reopen the workspace in Restricted Mode and verify that active API Emmet commands and completions stay disabled.
5. Close the Extension Development Host and confirm the backend process exits. Repeat with a workspace path containing spaces. The automated suite already verifies normal disposal at the process level.

## VSIX readiness and remaining limitations

The editor and backend contract is suitable for a VSIX packaging phase. Release readiness still depends on the manual editor checks, a backend distribution and update strategy, clean-machine installation and removal checks, and verification on the supported OS and minimum VS Code version. The client currently targets desktop C#, single-cursor insertion, bundled templates, and an in-memory catalog.
