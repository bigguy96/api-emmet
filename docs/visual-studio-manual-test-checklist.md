# Experimental Visual Studio 2026 checklist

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
