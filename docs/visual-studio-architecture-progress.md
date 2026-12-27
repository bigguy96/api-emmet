# Prompt 13A progress

## Phase 1 · Preparation complete

Baseline on 2026-12-27 was a clean `148d120`. Only [the separate 12E tracker](validation-progress.md) changed since the validated `2d33cb3`. Keep that checkpoint independent. This pass reuses the [validation report](comprehensive-validation-report.md), [regression matrix](regression-test-matrix.md) and [readiness assessment](visual-studio-readiness-assessment.md). The earlier conditional decision concerns starting design. The 13A implementation decision is pending.

### Verified in the repository

- The solution has seven projects. Core targets .NET 10 and owns parsing, resolution, generation and template rendering. CLI and Server consume Core. The VS Code extension runs a private stdio client. No Visual Studio project exists.
- ServerRpc, SchemaRpc and ProfileRpc expose 27 attributed methods. Inventory the wire contracts separately from transport cancellation in section 5. The [protocol](json-rpc-protocol.md) and [server guide](server-architecture.md) are starting references. Do not infer client permissions from server capabilities.
- [GenerationProfiles.cs](../src/ApiEmmet.Core/Generation/GenerationProfiles.cs) defines csharp-net10 and csharp-net472. The latter targets C# 7.3 with Newtonsoft.Json. Neither output target determines the extension runtime.
- [The VS Code manifest](../extensions/vscode/package.json) contributes 23 commands. Retain the seven additional actions in the later mapping review, including template browsing, inspection, scaffolding, reload, entry selection, all DTOs and method with DTOs.

### Discrepancies and constraints

- Corrected the older installed-only template restriction in [server architecture](server-architecture.md). [ProfileRpc.cs](../src/ApiEmmet.Server/ProfileRpc.cs) accepts directories. Clients must authorize pack roots before sending them. The [VS Code client](../extensions/vscode/src/profiles.ts) uses workspace trust and separate prompts. Visual Studio equivalents remain unverified.
- [DtoAbbreviation.cs](../src/ApiEmmet.Core/Generation/DtoAbbreviation.cs) requires `api:mtapi:dto:Pilot:model` and `api:weather:get:GetWeatherForecast:csharp-service:with-dtos`. The shorter examples in the brief do not request those DTO modes. Keep existing grammar.
- The requested generation-profiles.md, custom-templates.md and template-security.md are absent. [Template packs](template-packs.md), [security assessment](security-assessment.md) and [framework report](framework-validation-report.md) cover these topics. The implementation plan's older five-project description is historical.
- Carry forward [contract drift and response memory](technical-debt-register.md), [large-search timing](performance-baseline.md) and [distribution limits](packaging.md). The existing Windows VSIX evidence applies to VS Code only.

### Checks and changes

Reviewed Git delta, solution and project references, profile identifiers, DTO syntax, RPC declarations, contribution manifest and documentation. Reused prior results of 167 .NET and 26 extension tests. No builds or tests rerun for this documentation checkpoint. No runtime, fixture, SDK or installation changes.

## Execution log since d362110

**Sections 1–23 complete · CONDITIONAL GO for 13B.** Earlier 12E results remain historical. Next work starts with 13B milestones 1 and 2. Visual Studio host evidence requires an authorized development environment.

| Section | Result |
| --- | --- |
| 2 | Selected VSSDK and MEF subject to a C# host test. See [comparison](visual-studio-extensibility-comparison.md) and ADR 001. |
| 3 | Environment assessed read-only. SDK 10.0.405 available. No Visual Studio host detected. |
| 4 | Mapped host, process and authorization boundaries in [architecture](visual-studio-architecture.md). |
| 5 | Added [v1 exchanges](../tests/ApiEmmet.UnitTests/Fixtures/protocol-v1.json) and wired both clients. Build clean, 26 .NET tests and 15 TypeScript tests passed after correcting fixture typing. |
| 6 | Proposed a single VSIX project and one headless test project. Deferred a separate SDK. |
| 7 | Designed single-owner session lifecycle, bounded restart and orphan prevention. |
| 8 | Specified explicit expansion, conditional completion, cancellation and undo. |
| 9 | Mapped all 23 VS Code command contributions to native surfaces. |
| 10 | Deferred persistent explorer. Reuse the paged picker and preview. |
| 11 | Defined scoped overrides and invalidation. No new portable settings schema. |
| 12 | Specified minimal XML detection and ambiguity handling for both profiles. |
| 13 | Defined explicit opt-in, fail-closed policy and residual risks. |
| 14 | Recorded proposed latency, concurrency and memory budgets separately from 12E timings. |
| 15 | Defined x64 packaging, manifest floor, payload checks and signing gates. |
| 16 | Two self-contained backend processes passed isolation, both serializers and shutdown/EOF probes. IDE experiments deferred. |
| 17 | Separated headless, provisioned Windows and manual 13C release tests. |
| 18 | Seven ADRs complete. Host-dependent decisions remain provisional. |
| 19 | Added [13B roadmap](visual-studio-implementation-plan.md) with dependencies, tests and 13C handoff. |
| 20 | Linked design documents, ADRs and shared fixtures from current guides. Preserved 12E history. |
| 21 | Final clean compilation, 26/26 targeted .NET and 15/15 targeted TypeScript passed. See [test chronology](visual-studio-testing-strategy.md#reproduction-and-timing-issue) for the cancellation race and five isolated passes. No production change requiring a full rerun. |
| 22 | All 27 RPC declarations matched the inventory. Conditional go for the host probe and headless work. IDE-dependent release checks remain open. |
| 23 | Delivered [architecture and decisions](visual-studio-architecture.md), [feasibility evidence](visual-studio-feasibility-report.md) and [implementation handoff](visual-studio-implementation-plan.md). |
