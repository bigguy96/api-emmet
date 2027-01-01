# Technical debt register

13C.3 closed shared backend drift and added inventory gates. Follow [distribution findings](release-distribution-defect-register.md) for experimental registration, clean installation, storage limits, NuGet locks and hosted CI. Keep destination policy and manual sign-off open.

## 13C.2 host follow-up

Track [manual sign-off](release-manual-signoff-checklist.md), screen-reader announcements, scaling, genuine shared and unloaded projects, policy-restricted jobs, larger catalogs and isolated HTTPS. Monitor native timing tails and handles over longer sessions. See [host findings](release-host-defect-register.md).

## Release validation • 13C.1

See the [findings](release-defect-register.md). TD1 now includes a cross-client source digest, selected schemas and scaffold metadata. TD2 has bounded serialization and receiving in both adapters. Measure whole-catalog memory and sustained single-process use separately. Preserve the ten-second startup limit. Track routing approval, quota-limited mid-write failures, symbolic links, physical host interruption, xUnit migration and the packaging preset deprecation. Historical entries below describe earlier versions.

## Earlier records

## Visual Studio 0.5.0 · 2026-12-29

Retain coverage for stale views in modal review, including nonempty selections. Verify linked/shared documents, customized compile rules and project-system performance in larger solutions. Maintain manual project inclusion. Consider better pack diagnostics, group-specific capability explanations and a dedicated destination picker. Recheck DNS and private network policy before wider deployment. Add real storage fault, certificate and fresh-install tests in 13C. Always rebuild after a VSIX version change. See [evidence](visual-studio-advanced-customization-validation-matrix.md).

## Visual Studio generation · 2026-12-28

[0.4.0 results](visual-studio-intelligent-generation-report.md) cover mixed SDK and traditional C# projects. Follow up on in-root links, unloaded owners, slow hierarchy reads, active configuration changes, unsupported media guidance and accessibility. Optional headers are one backend switch. Keep physical-key, clean-machine and trusted local HTTPS checks outstanding. Investigate concurrent inventory verification without increasing startup deadlines.

## Visual Studio completion · 2026-12-28

The [live project gate](visual-studio-completion-validation-matrix.md) closes the preceding MVP editor fault-injection gap for the tested cases. Keep direct and Tab generation unavailable. Remaining work includes physical keyboard and snippet validation, automatic signature help timing, competing providers and cold-start profiling. Keep package signing, clean installation and uninstall in 13C.

## 13B.1 follow-up

The [managed adapter](visual-studio-rpc-client.md) now replays TD1 fixtures and limits received frames to 16 MiB for TD2. Remaining work includes response memory profiling, VSTHRD003 review of thread-independent tasks, policy revocation integration, native commit and keyboard checks, and installed-package servicing.

## 13A follow-up

TD1 is partially addressed by the [shared v1 fixture](json-rpc-protocol.md#shared-v1-contract-cases). Add a Visual Studio harness in 13B. TD2 now has a [proposed receive budget](visual-studio-backend-lifecycle.md), pending implementation and large-output checks. TD7 still needs evidence from actual project hierarchies. Other entries remain open.

This review separates recommendations from [implemented fixes](defect-register.md). Priorities refer to integration planning. They are not newly demonstrated security incidents.

## Architecture observed

The project graph flows from CLI and Server to Core. The server owns the in-memory catalog, transport and conversion to protocol records. Core owns the parser and normalizer, endpoint resolver, DTO graph, header and authentication projection, media selection, generation profiles and pack rendering. VS Code invokes a child over stdio. It owns prompts, trust, workspace settings, document checks, previews and undo. The consumers reference no engine assemblies. The test project launches SampleApi separately. No circular project reference, production SampleApi dispatch rule or IDE dependency in Core was found.

| ID | Priority | Evidence and impact | Recommended follow-up |
| --- | --- | --- | --- |
| TD1 | Before second client ships | TypeScript protocol types and C# records are maintained separately. Endpoint capability flags describe the default method. Combined DTOs and a selected pack can still fail. | Publish versioned golden exchanges covering defaults, conditional support, partial results and unknown fields. Reuse them in both clients. |
| TD2 | Before second client ships | Server framing limits input, but response serialization uses an ArrayBufferWriter and clients can receive larger results. The catalog bounds alias count and individual source size, not total normalized memory. | Set host receive budgets and measure large mixed solutions. Consider paged DTO results or a negotiated response limit with a structured diagnostic in a future revision. |
| TD3 | Before broader template distribution | Local paths assume stable files. Pack parsing and execution share a process with the catalog. A timeout does not provide OS isolation. | Retain explicit trust. Consider a separate resource-limited worker only if arbitrary third-party packs become a requirement. |
| TD4 | Next maintenance cycle | CSharpProjection combines argument allocation, URI composition and response typing in about 500 lines. LegacyProjection adapts projected type and condition strings. Helper names and wire formatting appear in two packs. | Prefer typed intermediate expressions if another target is added. Keep cross-profile compilation tests for common identifiers. |
| TD5 | Next maintenance cycle | CliApplication exceeds 500 lines, extension.ts approaches 500 and ServerRpc exceeds 300. Each maps generation errors differently. The CLI and server have separate transport policies. | Extract command handlers incrementally when changing them. Keep diagnostics, cancellation and partial DTO semantics consistent. Preserve explicit CLI HTTP inputs separately from IDE remote consent. |
| TD6 | Before public distribution | xUnit 2.9.3 is marked legacy. The locked packaging graph warns about a deprecated Secretlint preset. The repository lacks a project license. | Plan a separate test-tool migration and review upstream tooling. Resolve license and signing decisions before distribution. No major dependency upgrade in this run. |
| TD7 | Before enabling detection by default | Literal project parsing cannot evaluate imports, conditions, exclusions or all linked files. Project XML can contain sensitive settings. | Prefer host-supplied evaluated target metadata when already available with consent. Keep an explicit override. Avoid starting MSBuild for detection. |
| TD8 | Longer-term validation | The suite exercises concurrent responses, timeouts, stale editors and short working-set samples. It does not establish long-run leak freedom, native .NET Framework 4.7.2 runtime parity or complete UI compatibility. | Add scheduled soak runs, dedicated 4.7.2 runtime coverage and manual IntelliSense, keyboard and accessibility checks. |

No new abstraction or Visual Studio project was added as a result of this review.

## Visual Studio MVP · 13B.2

- Before broader editor integration, complete the [remaining live checks](visual-studio-mvp-validation-matrix.md) including unsaved buffers, multiselection, projection hosts and interrupted requests. Preserve the modal single-edit policy until these pass.
- Revisit same-user installation mutation, signed distribution, uninstall and clean account validation in 13C. Consider handle-based source grants in a future protocol revision.
- Evaluate search beyond 200 ranked matches, theme/accessibility, localized diagnostics and performance percentiles before parity. Retain explicit profile selection and JSON override until the richer option UI exists.
