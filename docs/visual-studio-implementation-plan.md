# Prompt 13B · Incremental Visual Studio implementation

13C.3 follow-up covers actual VSIX installation and suffix registration. Track [DIST-03](release-distribution-defect-register.md) before extending host or edition claims.

The [13C.2 host matrix](release-host-validation-matrix.md) supersedes the planned host checks below. Carry remaining physical and assistive checks into sign-off. Keep clean installation, upgrade and removal separate.

13C.1 follow-up is tracked in [release validation](release-validation-progress.md). Carry the stale-document gate into 13C.2 alongside physical input, host coexistence and accessibility. Keep installation and servicing certification in 13C.3.

13B.3C implemented [pack management, HTTPS and reviewed files](visual-studio-advanced-customization-report.md). 13C should validate the exact packaged archive in isolation, installation and removal, real project inclusion and keyboard/accessibility behavior. Keep automatic project edits disabled.

13B.3B delivered [intelligent generation](visual-studio-intelligent-generation-report.md). For 13B.3C prioritize project-system edge cases, accessibility and reproducible host automation. Keep file writes and distribution behind separate review. The following earlier milestones retain their original scope.

Milestone 11 delivered native progressive suggestions with optional automatic triggers. The [13B.3A report](visual-studio-completion-report.md) permits independent generation work while activation remains explicit and generated edits require review. Keyboard sign-off and automatic parameter help remain open.

> For milestones 5–10 see the [13B.2 report](visual-studio-mvp-report.md) and [matrix](visual-studio-mvp-validation-matrix.md). The modal MVP keeps choices in memory, uses explicit per-file grants and omits automatic restoration. Uninstall and clean-machine certification are still open.

## Prompt 13B.1 · Windows x64 foundation

Milestones 1–4 are implemented for the local foundation. See the [13B.2 handoff](visual-studio-foundation-report.md) before adding catalog controls. Keep the remaining editor acceptance work separate.

The original 13A assessment follows.

**Entry decision — CONDITIONAL GO.** Begin with isolated host verification and the headless contract. Plan paths relative to [the proposed adapter](visual-studio-architecture.md#proposed-repository-layout). Each milestone ends with an automated or explicitly identified host check and an updated evidence log. Complexity is relative. S is a localized task, M spans several components, L involves concurrency, host composition or trust.

## MVP · local, explicit and reviewable

| ID and objective | Requires | Files and work | Acceptance and tests | Risk / size |
| --- | --- | --- | --- | --- |
| 1 Prove the host | Approved 2026 environment | Scratch EmmetProbe, then project, manifest, Commands.vsct and ApiEmmetPackage.cs | [Exp steps](visual-studio-feasibility-report.md) prove command, MEF discovery and one reversible edit. Gate provider separately if composition fails | SDK binding / L |
| 2 Speak v1 | Existing JSON fixtures, independent of 1 | Backend/RpcClient, protocol records and contract tests. Check host library versions, bounded framing and cancellation | Replay raw cases and assert numeric and string IDs, unknown fields, overflow, timeout and EOF. No IDE needed for fake streams | Version drift / M |
| 3 Enforce activation | 1 | Settings/TrustDecisions, Options and UI/Output. Add enabled state, grant invalidation, safe diagnostics and limits | Denial prevents all reads and startup. Tests reject solution executable overrides and sensitive logs | Implicit trust / L |
| 4 Own the process | 1–3 | Backend/ProcessOwner, CatalogSession and packaging/PublishBackend. Pin installed paths, attach job, initialize lazily and drain | Simulate concurrent starts, project switches and stale replies. Host test two instances, crashes, cleanup and restart | Orphans / L |
| 5 Manage local APIs | 4 | Commands and CatalogSession. Implement load, list, unload and reload with aliases | Courier JSON and Archive YAML coexist. Invalid reload retains revision. Reject unapproved path and duplicate alias | Partial mutation / M |
| 6 Select explicit target | 2, 3, 5 | Settings/ProjectContext, PackSelection and options UI. Offer both profiles and built-in entries, display dependencies | Confirm legacy and modern selection propagate through preview. Missing capabilities disable incompatible choices | Wrong default / M |
| 7 Browse endpoints and schemas | 5 | UI/Picker and inspect commands. Add pagination, method filters and details | Query and inspect unrelated documents, cancel obsolete searches, show diagnostic for ambiguous selector | Stale page / M |
| 8 Review and expand | 6, 7 | Editor/ExpansionCommand, EditGuard and UI/Preview. Validate and render asynchronously, show support files | Headless state comparison plus real unsaved buffer, exact range, indentation, CRLF, single Undo, switched or closed view tests | Wrong-document edit / L |
| 9 Generate DTOs | 6–8 | Commands, Preview. Add model, dependency scopes and combined output | Verify namespace, partial results and unsupported schema diagnostics. Compare representative source to existing profile expectations | Dropped dependencies / M |
| 10 Package local MVP | 1–9 | packaging/VerifyArchive and README. Verify both template sets, notices and shell registration | Private x64 build and experimental install work with no checkout or PATH dotnet. Validate uninstall on disposable instance | Missing payload / L |

A local MVP can use explicit commands with approved built-ins. It must clearly decline unsupported operations. Preview multi-file results without silently inserting one incomplete file. Do not enable automatic activation, remote loading or pack discovery via default settings.

## Parity increments before broader validation

| ID and objective | Requires | Files and work | Acceptance and tests | Risk / size |
| --- | --- | --- | --- | --- |
| 11 Progressive suggestions | 8, successful provider experiment | Editor/CompletionSource and query scheduler. Offer alias, method, operation, entry and schema modes | Compare unrelated APIs, measure canceled queries, manually check Tab, Enter, Escape, snippets and other providers. Disable on composition conflict | IntelliSense conflict / L |
| 12 Project-aware selection | 6 | ProjectContext and project event hooks. Send bounded literal values and re-evaluate on changes | SDK, classic, linked, conditional, ambiguous and unsupported cases prompt correctly. Test against real hierarchies | Incomplete context / L |
| 13 Authentication and media | 7–9 | UI/Picker and option mapping. Choose security alternative, headers, media and download ownership | Confirm negotiated flags and companion files with SampleApi. No credential fields or values in calls | Unsafe defaults / M |
| 14 Custom templates | 3, 6, 8 | PackSelection and UI/Preview. Add authorization before validation, reload and selection | Reject unapproved and changed roots, links and invalid packs. Compare preview with CLI on a trusted synthetic pack | Trust race / L |
| 15 Scoped file output | 9, 14 | UI/Preview and reviewed file writer. Generate all DTOs and scaffold packs with preflight | Test collisions, parent replacement, exclusive creation, approved overwrite, unchanged target and partial failure | Data loss / L |
| 16 Opt-in HTTPS | 3–5 | CatalogSession and approval dialog. Explicit origin policy and controlled process replacement | Controlled handler tests cover refusal, redirect rejection, reapproval, failure and local recovery. No external dependency in CI | Egress / L |
| 17 Candidate verification | 10 and enabled parity features | Tests, package scripts and runbook. Rebuild candidate and inventory | Pass enabled workflows and disabled-feature tests. Record skips, defects and exact build identifiers | Coverage gaps / M |

Optional later work includes a persistent explorer, synchronous commit of precomputed safe edits, cross-editor configuration and ARM64. Each requires new evidence. Keep the explicit command as fallback. Prompt 13C owns the [separate validation and distribution gates](visual-studio-testing-strategy.md), including actual installed builds and a release decision.
