# C# editor integration

Version 0.3.0 adds [native segment completion](visual-studio-completion-architecture.md). The host owns segment commits. Focus loss invalidates suggestions. Generated replacement remains a separate preview and undo transaction. The [live gate](visual-studio-completion-validation-matrix.md) covers project and untitled views.

> The shipped MVP uses Editors and EditorTarget in EditorTarget.cs with EditorText in Backend. Document-frame changes, caret, selection, edits and closure cancel work. The modal preview owns focus, so focus loss alone cannot stand in for document change. Insertion rechecks the original direct visible C# view and exact immutable snapshot, then uses one undo transaction. See the [evidence matrix](visual-studio-mvp-validation-matrix.md).

## Safe default

Use an explicit Expand Abbreviation command with a user-assignable shortcut. Obtain the active [text view](https://learn.microsoft.com/en-us/dotnet/api/microsoft.visualstudio.textmanager.interop.ivstextmanager.getactiveview?view=visualstudiosdk-2022) through the editor adapter. Accept a writable C# document, one caret and an unambiguous contiguous span. Skip projections, multiple selections, read-only regions and ambiguous mappings. Unsaved buffers work by identity, never by reopening a path.

1. On the UI thread capture solution epoch, active view, buffer and immutable snapshot, caret, selection, complete abbreviation span and text, alias revisions and effective settings version. Accept exact selection or the token around the caret. Preserve URI escapes, avoid a member access or URL prefix, stop at C# delimiters. This is token location only. Core validates the grammar. Avoid automatic suggestions in strings and comments when classification is uncertain.
2. Link cancellation to view close, active document switch, buffer edit, caret movement, settings change, cancellation command and solution close. Resolve via abbreviation/validate and abbreviation/expand off the UI thread. Reject ambiguous aliases or unsupported generation, present diagnostic choices and offer preview for additional files.
3. Return to the UI thread. Compare every captured identity and revision, including the current snapshot and original text. Never retarget the current view. An explicit preview may steal focus. Reacquire and revalidate the original view before insert or require a new invocation. Dispose listeners on all paths.
4. Preserve leading whitespace outside the span. Normalize generated line endings to the local line break or document preference. Add the line's indentation to nonempty continuation lines only. Preserve trailing text. Use one [undo transaction](https://learn.microsoft.com/en-us/dotnet/api/microsoft.visualstudio.text.operations.itextundohistory?view=visualstudiosdk-2022) and one ITextEdit.Replace. Complete only after successful Apply. On cancellation or rejected edit cancel the transaction. If history is unavailable offer copy or preview. No formatting pass or implicit save. Test one Undo restores the exact buffer.

## Progressive completion

Export an IAsyncCompletionSourceProvider via MEF for editable C# document views. InitializeCompletion only identifies a candidate span synchronously. Use [GetCompletionContextAsync and GetDescriptionAsync](https://learn.microsoft.com/en-us/dotnet/api/microsoft.visualstudio.language.intellisense.asynccompletion.iasynccompletionsource?view=visualstudiosdk-2022) for cancellable work. Do not force a new session on every key. If Roslyn owns a conflicting span, decline participation and retain the command.

| Input | Source and behavior |
| --- | --- |
| api: | Cached api/list aliases and standard method hints. Preserve both paths for aliases named like methods. |
| api:get:GetPilotById | abbreviation/suggest without alias. Offer qualified matches on ambiguity. |
| api:mtapi:get:GetPilotById | Filter by alias, method and query. Show route, summary, support and diagnostics. Use returned spelling. |
| api:mtapi:dto:Pilot:model | schema/search with dtoGeneration. Escape schema segment and show name, alias and property count. |
| api:weather:get:GetWeatherForecast:csharp-service:with-dtos | template/list for entry choices. Only offer combined mode for an explicit alias and service template with DTO support. Recheck generation at invocation. |

Pilot examples require a matching loaded API. Keep unsupported operations informational. Limit backend requests to partial operation or schema matches. Use summary fields for details and inspect on demand.

[TryCommit](https://learn.microsoft.com/en-us/dotnet/api/microsoft.visualstudio.language.intellisense.asynccompletion.iasynccompletioncommitmanager?view=visualstudiosdk-2022) runs synchronously on the UI thread. Never block it or start a delayed unguarded edit. Initially commit only the selected abbreviation with native completion, then expand explicitly. Tab and Enter follow IDE settings. Escape dismisses and cancels. No global key binding, no interference with snippets, Copilot, IntelliSense or other providers. Later evaluate a synchronous replacement only for an already reviewed, cached single result tied to that exact snapshot and explicitly selected item. Otherwise defer to native behavior. C# participation, colon triggering and key precedence remain host experiments.

## Command map

Expose named commands under Tools → API Emmet and command search through VSCT. Verify discoverability and conflicts on the target SKU. The 23 manifest entries below use their apiEmmet suffix. The shell displays localized labels. M means initial workflow, P means parity work before optional explorer enhancements.

| VS Code equivalents | Visual Studio placement and behavior | Stage |
| --- | --- | --- |
| loadSpecification, reloadSpecifications, unloadSpecification | Tools, local file picker and aliases. Remote is a separate authorized choice. | M |
| browseEndpoints, inspectEndpoint | Search dialog, detail pane, endpoint/inspect | M |
| browseSchemas, inspectSchema | Same dialog with schema mode and schema/inspect | M |
| expandAbbreviation | Editor context menu and bindable command | M |
| previewGeneratedCode | Editor context and read-only native text view | M |
| selectGenerationProfile, selectTemplate | Command override and Tools → Options defaults | M |
| restartBackend, showOutput | Tools and dedicated Output pane | M |
| generateDto, generateEndpointDtos | Schema and endpoint context actions. Single DTO and dependency scopes. | M |
| generateAllDtos, generateMethodWithDtos | Alias and endpoint actions with file review | P |
| selectTemplatePack, browseTemplates, inspectTemplate | Pack picker and manifest properties | P |
| validateCustomTemplates, reloadTemplates, createCustomTemplatePack | Tools, authorized discovery and exclusive scaffold writes | P |

Authentication alternative, optional headers, request and response media, ownership and download choices belong in generation dialogs. There is no sign-in command. Add explicit Copy, Insert and Save actions to preview, not new RPC methods.

## Explorer decision

Defer a persistent ToolWindowPane until the searchable dialog is tested. Reuse its view model in a native WPF tool window. An alias tree feeds paged endpoint and schema tabs. Apply method and text filters server-side. Endpoint inspection supplies description, parameters, body, responses, security alternatives and media. Schema inspection supplies properties and composition. Request schema/generateDependencies for the selected scope to list proposed files. There is no dependency graph endpoint. Do not reconstruct one. Provide profile and template selectors, preview, copy, guarded insertion and reviewed file creation. Clear stale panes on unload, restart or revision change. Render metadata as plain text.
