# Host findings · 13C.2

Both findings affect Visual Studio Community 2026 18.13.2 x64, API Emmet 0.5.0. Tested fixes in experimental build ADC54F33. Full digests are in the [report](release-host-validation-report.md). No open confirmed Critical, High, Medium or Low defects. Untested cases remain in the [matrix](release-host-validation-matrix.md). Keep the six historical [13C.1 findings](release-defect-register.md) separate.

## HV-01 · Medium · WPF workspace · resolved

- Reproduce by inspecting the read-only file authorization path and generated source with UI Automation. The labeled alias and generation metadata had names. Both main read-only Edit elements had empty names.
- Expected a distinguishable purpose for each control. The shared details TextBox was added directly to the panel, bypassing the naming helper. The starter and pack views reused it. This can make it difficult to identify the authorized path or review source with assistive technology. No grant bypass or data exposure observed.
- Assigned purpose-specific names in Workspace, PreviewWindow and OutputWindow. Marked status as a polite live region using the Framework automation types.
- Regression via UI Automation found Local specification authorization and file path, Generated source, Template pack details, API Emmet details and Starter file contents. The driver read source and compared its bytes to actual output. Repeat the screen-reader test in [manual sign-off](release-manual-signoff-checklist.md). Spoken announcements and focus order remain unverified.

## HV-02 · High · project revalidation · resolved

- In a disposable SDK net10.0 project, load Smart as smart. Review `api:smart:post:Create:csharp-service:with-dtos` in Debug against a fresh folder. While the modal remains open use DTE to activate Release. Authorize creation.
- Expected no files until a new review. Interim 30CF076B created ApiClient.cs and Widget.cs. The snapshot included ownership, view and framework but omitted the active solution configuration and platform. A user could apply reviewed output in a changed build context. Both files were reviewed, in the approved folder, with no overwrite or credential exposure.
- ProjectReader now reads the active configuration and platform through Visual Studio automation. ProjectContext includes both in comparisons used by preview, insertion and output. No project evaluation added. ProjectTests covers same and changed values. OutputTests checks rejection before file B.cs is created.
- Targeted tests passed 11/11. Live repeat on ADC54F33 reported Project changed and two Unattempted entries, zero files. Switching after a single-source preview produced an editor-context warning. Both.cs remained saved with its original abbreviation selected. Unchanged two-file output matched both reviewed byte sequences.
- Limits include switches away and back between observations, project-specific remapping within an unchanged solution configuration and unavailable automation metadata. This is point-in-time revalidation. No claim against arbitrary same-user races.

## Packaging follow-up · development tools

The saved npm audit isolated a moderate advisory to a nested minimatch 11.0.10 entry under VSCE after the override update. An offline clean-install dry run still selected the older copy. Removed the redundant development-only entry and repeated the dry run. Only 11.0.33 was selected. The package excludes VSCE and minimatch. No runtime defect was demonstrated. Retain a fresh audit and clean build-tool installation for 13C.3. See [artifact evidence](release-host-validation-report.md).
