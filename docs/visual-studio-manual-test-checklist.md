# Experimental Visual Studio 2026 checklist

Start with the [13C.2 timed sign-off](release-manual-signoff-checklist.md). Repeat a pending Insert and reviewed folder approval across Debug → Release, even when both configurations use the same framework. Expect no mutation. Repeat without switching and compare exact bytes.

## Advanced customization · 0.5.0

1. In an authorized disposable hive load Courier as dispatch. Review the built-ins, then create a starter in a new empty local folder. Verify every path and confirm it remains unloaded. Cancel validation and check that generation still uses built-ins.
2. Authorize that exact root. Check ID, version, profiles, modes, dependencies and capabilities. Confirm use separately. Modify a fragment and verify generation and pending writes fail until reload. Test incompatibility, unload, cancellation and restart.
3. Decline HTTPS activation and URL approval separately. Use only a test endpoint with valid trust to verify successful retrieval, then test failed reload retention, redirect and certificate rejection. Ensure browsing and typing cause no fetch.
4. Select DispatchRecord and CargoAddress across search pages. Review selected and all results. Inspect files, switch projects with and without a selection before submitting, and expect zero files. Repeat with linked/shared documents. Try a junction and pre-existing file. Verify original bytes remain unchanged.
5. Submit an unchanged plan, compare every byte and inspect actual Compile membership in default, customized and traditional projects. Cancel a larger batch and inspect every status. Simulate disk-full and access errors on isolated storage only. Do not test on user documents. Verify keyboard navigation, screen readers and native completion after pack changes.

## Intelligent generation · 0.4.0

1. Load extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests/Fixtures/Smart.yaml as smart. Use disposable SDK net10.0, SDK net472, classic v4.7.2 and dual-target projects. Compare detected targets and request and session overrides. Clear the override. Try linked, shared, unsaved and miscellaneous C# documents. Expect manual selection for ambiguous ownership.
2. Expand `api:smart:get:Both:csharp-service`. Check AND, redaction, required and optional headers. Preview, return with Back, exclude optional headers, preview again and inspect the difference. Insert and Undo once. Verify no save, formatting or default-header mutation. Use Either to check OR and explicit anonymous access.
3. Try POST Choose, Upload, Batch, Raw and Form and GET Download. Verify explicit choices, file names, ownership, streaming and metadata. Check Create with DTOs. Review each file and verify multi-source insertion is disabled. No endpoint should be contacted.
4. Change document or project while generating. Change target or reload while reviewing. Reject stale insertion. Restart and check that a fresh load is required. Close the solution and confirm child exit.
5. With a physical keyboard check focus, screen reader labels, high contrast, Escape, native typing, snippets and signature help. Test long labels and narrow screens. Record version, configuration and observations separately from automation.

## 0.3.0 completion checks

Use the [user guide](visual-studio-user-guide.md) to deploy the production package alone into an approved experimental suffix. Open a disposable C# project. Keep the original probe disabled during physical key tests if possible. It has its own synthetic api:demo item.

1. Before authorization, type api: and invoke List Members. Expect no API Emmet items, new child process or prompt. Enable the solution and load Courier and Archive as dispatch and tree.
2. With automatic completion off, explicitly invoke List Members. Enable automatic suggestions in Tools → Options → API Emmet → Completion. Start a blank line, type api: and select dispatch. Type each colon yourself, choosing GET, fetch_dispatch and csharp-service. Test Backspace and Escape while results are pending. Expect one segment per choice, no duplicate punctuation, no generated code and no unexpected reopening.
3. Try Tab and Enter on soft and explicit selections. Confirm native behavior and no code generation. Bind Tools.ExpandAbbreviation to an unused shortcut. Review, insert and Undo once. Check exact text. Repeat with tree and a DTO. Check that companions disable insertion.
4. In a normal C# method try a local variable, string member, System.Console.WriteLine( and parameter information. Test the installed for snippet shortcut through placeholder navigation. Verify ordinary Tab indentation, comments, strings, XML docs, inactive directives and a second keymap. Compare with API Emmet completion disabled. Record physical key sequences, VS build and any other active completion providers.
5. Switch views or close the source mid-query. Repeat while unloading, reloading and restarting. No old item should change a buffer. Quit the test IDE normally and verify its owned backend exits.

### Reproduce the automated driver

In a fresh checkout using PowerShell 7 on Windows, run the following from a VS Developer shell. Use only the reserved ApiEmmet13B hive. The script refuses an existing artifacts/Gate directory. Choose Gate for the original editor tests or Native for the broker checks. The synthetic project intentionally contains an unexpanded abbreviation.

~~~powershell
pwsh -File extensions/visualstudio/tests/Host/prepare.ps1 -Driver Native
msbuild artifacts/Gate/Probe/EmmetProbe.csproj /restore /p:DeployExtension=true /p:VSSDKTargetPlatformRegRootSuffix=ApiEmmet13B
& "$env:VSINSTALLDIR\Common7\IDE\devenv.exe" /RootSuffix ApiEmmet13B /Log "$env:TEMP\EmmetCompletion.xml" "$PWD\artifacts\Gate\HostTest.sln"
~~~

Enable the synthetic solution and load the aliases above. Choose csharp-net10. Run the probe's **Replace api:demo** command once. The driver uses this existing test command slot, checks the solution path and suffix, and operates only on disposable buffers. Read the EmmetGate records in the log. Check each expected item and stale result individually against the [matrix](visual-studio-completion-validation-matrix.md). The final marker alone is insufficient. The Gate driver opens Switch.sln at the end. Native restarts the backend. Exit without saving synthetic changes. Restore the ordinary probe from extensions/visualstudio/experiments/EmmetProbe with the same explicit deployment suffix when done.

Use a disposable x64 test account or approved development environment. Close the test hive before rebuilding. Never use the primary instance, reset an existing hive, or double-click a VSIX for this procedure. Use a fresh suffix if ApiEmmet13B belongs to a different test. Update both deployment and launch arguments together.

## Launch and debug

1. Follow [build and archive verification](../extensions/visualstudio/README.md). Run the commands below from the repository root in Visual Studio 2026 Developer PowerShell. Use an empty local saved .sln created for testing. Avoid private solutions.
2. Set the suffix in both commands. The optional probe is separate from the foundation. Omit the probe deployment if testing only the four foundation commands.

~~~powershell
$suffix = 'ApiEmmet13B'
$base = 'extensions/visualstudio'
msbuild "$base/src/ApiEmmet.VisualStudio/ApiEmmet.VisualStudio.csproj" /restore /p:DeployExtension=true /p:VSSDKTargetPlatformRegRootSuffix=$suffix
msbuild "$base/experiments/EmmetProbe/EmmetProbe.csproj" /restore /p:DeployExtension=true /p:VSSDKTargetPlatformRegRootSuffix=$suffix
$instance = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -version '[18.0,19.0)' -requires Microsoft.VisualStudio.Component.VSSDK -property installationPath
& "$instance\Common7\IDE\devenv.exe" /RootSuffix $suffix /Log "$env:TEMP\ApiEmmet13B.xml"
~~~

3. To debug, open the extension csproj in the development IDE, set a breakpoint in InitializeAsync or ExecuteAsync and use Debug → Attach to Process on the experimental devenv PID. Verify its command line contains the test suffix. Alternatively use F5 after the explicit deployment above. The project starts devenv with /RootSuffix ApiEmmet13B /Log and defaults deployment off. Repeat explicit deployment after code changes.
4. If a menu is missing inspect the activity log for the package GUID, load errors and package paths. Inspect the experimental profile's ComponentModelCache error report for MEF errors. Do not remove the profile.

## Acceptance checks

Automated means exercised via DTE, process observation, UI automation or logs. Manual means behavior still needs a person to verify.

| Check | Procedure and expected result | Evidence |
| --- | --- | --- |
| 1 Launch | Open only the synthetic solution. No package load error. | Automated |
| 2 Tools menu | Inspect Tools → API Emmet and four labels. | Command IDs resolved automatically. Verify visual placement manually |
| 3 Lazy startup | Check process tree before any command. No child. | Automated |
| 4 Status | Backend Status shows Disabled and starts nothing. | Automated |
| 5 Denial | Enable, choose No. Restart stays unavailable. No child. | Automated denial and no child. Check menu appearance manually |
| 6 Consent | Enable again, read the displayed solution path, choose Yes. | Automated on synthetic solution |
| 7 Handshake | Check Status for Ready, protocol v1, local only and owned PID. | Automated |
| 8 Output | Show Output and select API Emmet. Confirm event names, no payload or path and readable messages. | Pane writes and mirrored activity records verified. Visual display manual |
| 9 Restart | Restart, wait for Ready. Previous PID gone, new PID active. | Automated |
| 10 Close | Close solution. Backend stops and consent expires. | Automated |
| 11 Exit | Close IDE with only a disposable test solution. Check child exit by PID. | Forced host exit verified. Check normal active-session exit manually |
| 12 Editor | Use the isolated probe steps below. | Mixed |

## Probe only

In an editable C# file type // api:demo on a line. Place the caret immediately after demo. Tools → EmmetProbe → Run Emmet Probe writes a marker and requests broker items. Check the log for Broker returned demo and description. Replace api:demo waits 500 ms then changes only the token to /* EmmetProbe */. One Undo restores it. Repeat while moving the caret, changing selection, typing, switching documents or closing the original. No delayed result should apply. These saved-buffer checks ran automatically. A new untitled C# document with unsaved changes and a Visual Studio temporary backing file also passed replacement and one Undo.

Repeat in a new never-saved C# buffer. Try typing api: and invoking Ctrl+Space with api:de. Check the demo description. Verify Tab, Enter, Escape and ordinary C# suggestions with and without snippets and any installed Copilot provider. The probe relies on native commit. Record the exact build and editor settings. Key handling, automatic colon triggering and provider coexistence are manual checks. Do not enable production completion on this evidence alone.

## 0.2.0 MVP follow-up

Use the [user guide](visual-studio-user-guide.md) for the production-only build and deployment. Follow the [host matrix](visual-studio-mvp-validation-matrix.md) in order, then run the outstanding interruption and unsaved-buffer checks at its end. Record Visual Studio build, package hash, whether each edit was rejected, the exact buffer before and after Undo, and the child PID before and after closing the experimental instance. Do not save test documents over existing sources.
