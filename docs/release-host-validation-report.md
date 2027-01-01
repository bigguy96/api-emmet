# IDE host validation · Prompt 13C.2

**CONDITIONAL GO — Independent packaging certification may proceed with documented restrictions.** Use the unsigned Windows x64 candidates below for 13C.3 in isolation. Public distribution remains unauthorized. Physical input, assistive technology and the outstanding policy decisions remain release conditions.

## Scope and state

A–F and the Phase G regression ran on feature/visual-studio-integration, starting clean at 4c1d628. The continuation found the work saved at d17be7b with a clean tree. Phase G finished on that branch and commit with unstaged documentation and one development lockfile correction. No runtime changes during the continuation. No primary installation, trust change, signing, publication or source-control operation by the validation runner. The installed experimental extension and separate test probe remain confined to ApiEmmet13B. The disposable IDE processes exited.

The [progress log](release-host-validation-progress.md) records the sequence. This closeout checked the retained logs, CSV, project lists and archives. It did not repeat the full suite or the sustained session. The exact final VS Code archive received a new isolated installed-host check.

## Automated regression

| Component | 13C.1 | 13C.2 passed | Failed | Skipped |
|---|---:|---:|---:|---:|
| Shared engine, CLI, server, contracts and integration | 170 | 170 | 0 | 0 |
| VS Code | 33 | 33 | 0 | 0 |
| Visual Studio adapter | 100 | 102 | 0 | 0 |
| Unique total | 303 | 305 | 0 | 0 |

The two new cases cover configuration and platform identity and one sustained session. Repeated and installed-host checks are excluded from the total. Shared, fixture, shell and consumer builds logged zero compiler warnings and errors. TypeScript compilation and ESLint passed. Loopback TLS and the junction assertion ran. The 24 intelligent and 10 advanced independent consumers compiled. Six generated-program loopbacks passed. Separate reviewed-output builds exercised both project styles. No external API execution.

## Host results

- **Visual Studio Community 2026 18.13.2.** DTE and UI Automation exercised denial, explicit authorization, catalog management, search, preview, custom packs and file creation. The production MEF provider committed eight exact abbreviation segments. Roslyn returned ordinary C# items. Automatic signature help was active at 750 and 2,250 ms and explicit Parameter Info worked. No physical-key claim. See the [evidence matrix](release-host-validation-matrix.md).
- **Projects.** SDK net10.0, SDK net472 and classic v4.7.2 selected the expected profiles. Multi-target, shared, linked, unloaded, unsupported, miscellaneous and 50-project fallback cases required a choice. Manual session and request overrides worked. Project inclusion followed actual Compile rules and the seven mixed-solution project hashes stayed unchanged. See [compatibility](release-host-compatibility-report.md).
- **Editor and output.** Held results failed after caret, selection, direction, content, document, catalog, profile, backend and solution changes. Valid insertions preserved surrounding text and were reversible in one Undo. Configuration switching blocked Insert and creation. Document switches with and without selections wrote zero files. The stable two-file control matched both preview byte arrays. Conflicts, path changes and directory replacement did not overwrite existing content. No guarantee against arbitrary same-user races.
- **Lifecycle.** Two experimental IDEs maintained separate prompts, catalogs and children. Abrupt termination stopped only the corresponding backend. A controlled crash faulted the surviving session. Restart recovered with an empty catalog. Closing during startup stopped the child. Reopening required authorization.
- **Findings.** [HV-01 and HV-02](release-host-defect-register.md) resolved one Medium accessibility issue and one High stale-context issue. Open confirmed host defects by severity are Critical 0, High 0, Medium 0 and Low 0. UI Automation verified named read-only fields. No formal accessibility claim. See [accessibility](release-accessibility-report.md) and [usability](release-usability-report.md).
- **Performance.** Final warm automatic completion measured 63 ms median, 74 ms P95 and 83 ms maximum across 31 samples. Historical median/P95 was 63/66 ms. The earlier 264 ms outlier remains recorded. One backend ran 30 minutes through 2,222 rounds and 8,888 workload groups. All unload samples had zero aliases and zero pending RPCs. Runner handles plateaued and the child exited. This bounded observation does not establish long-term stability. See [measurements](release-host-performance-report.md).
- **VS Code 1.151.1.** Development hosts passed trusted, restricted, multi-root, compatibility and concurrent-window checks. The final installed VSIX passed trusted and restricted checks with no dotnet on PATH, including aliases, completion, native previews, DTOs, transfers, restart, crash recovery and cleanup. The installed writer rejected directory substitution and respected simulated conflict choices. Controlled Node peers covered framing, pending limits and disposal. The packaged binary path check passed. The optional remote URL was unset.

## Final unsigned packages

| Host | Path from repository root | Entries | Bytes | SHA-256 |
|---|---|---:|---:|---|
| Visual Studio 0.5.0 | `artifacts/visualstudio/ApiEmmet.VisualStudio-advanced-customization-win-x64.vsix` | 300 | 88,336,467 | `B224CB54AA57201E2B77040B52F9FFF682B8BA7E82D4FDA395BA45BB5965FBED` |
| VS Code 0.1.0 | `artifacts/vsix/api-emmet-0.1.0-win32-x64.vsix` | 336 | 39,681,057 | `11AE7F2BBE640A28B1E8BEDF2858B935EFBC74CBF42C626EB1FCA27BF9A8EC6B` |

Desktop verify.ps1 passed. The final archive and the shell build output have identical hashes. The live-tested VS archive preserved as `artifacts/hvInstalled.vsix` has SHA-256 `ADC54F33BC86FE48BE7F8E4EA473D73BC09C4DE0436A5BFC0DFB76251FF7137D`. All 299 extracted entries matched the experimental installation. Of 300 archive entries, 298 matched the final build byte for byte. Only the generated installer directory name in catalog.json and manifest.json differed. The extension manifest, adapter, registration, notices and backend were unchanged.

The recorded Code packaging command completed before interruption. Its resulting digest matched the current file and standalone verify-vsix.mjs. All 13 packaged JavaScript files matched build output. The final installed check resolved the bundled executable from the isolated extension location, confirmed Restricted Mode prevented startup, and verified no surviving child after exit. The launcher removed its temporary installation. This does not certify clean-machine servicing.

| Backend inventory | Files | SHA-256 of sorted lowercase digest, space and relative path rows, LF separated without terminal LF |
|---|---:|---|
| Visual Studio staged backend.sha256 | 271 | `E9FA1DF9F3D996B209954C538FB6046690CFDEAC2BED4A9FA0331364279E9CA6` |
| VS Code extracted inventory | 271 | `3B081FE94EBBD604C48C9207260E48587AE9BF42D61F4F96BAA58CE3641D9278` |

All 271 VS entries matched staging. Code shipped the same paths, with 268 exact hashes. ApiEmmet.Core.dll, ApiEmmet.Server.dll and ApiEmmet.Server.exe carry different source revisions, d29867a for the earlier staged build and 4c1d628 for Code. In-memory comparison yielded identical bytes after masking only the two revision strings and, for the DLLs, the COFF timestamp and single module GUID. Neither archive was modified. Do not substitute one inventory for the other.

Each archive contains 26 template files including manifests for csharp-net10 and csharp-net472 and 23 matching notice files. Package checks and entry scans found no test drivers, fixture secrets or local developer paths in first-party payloads. Three vendor libraries retain upstream CI runner paths. The VS Code runtime dependency is vscode-jsonrpc 8.2.1.

**Build tool follow-up.** Packaging logged a deprecated secretlint preset and moderate development dependency advisories. The retained production-only audit reported zero. The saved lock still resolved a nested minimatch 11.0.10 despite the existing 11.0.33 override. Removing that redundant development entry changed the offline npm clean-install dry run to one 11.0.33 resolution. No scripts, runtime dependencies or packaged files changed. A fresh online audit and a clean toolchain install with the revised lock remain for 13C.3. The tested VSIX predates this lock cleanup. No new clean-audit claim.

## Restrictions and handoff

1. Use isolated synthetic inputs and private output directories. Preserve explicit approval, preview and create-new semantics. Clean installation, upgrade, removal and distribution certification belong to 13C.3.
2. Complete the [maintainer checklist](release-manual-signoff-checklist.md) before broader release. Physical key handling, full snippet navigation, native confirmation, screen-reader output, high contrast, scaling and visual focus remain Not Tested. Native UI automation does not satisfy these checks.
3. Keep successful remote use restricted. The development certificate was untrusted. No machine trust changes or bypasses. The isolated TLS fixture cannot establish live host success. DNS, private destinations and proxy policy still need maintainer decisions.
4. Retain the matrix limitations for provider coexistence, restrictive job policies, storage exhaustion, filesystem races and unmeasured timing cases. Confirm licensing, redistribution, publisher identity and signing before public distribution.
