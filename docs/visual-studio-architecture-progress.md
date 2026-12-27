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

## Current checkpoint and remaining work

Paused after preparation. No blocker to research. **Resume with section 2** using current official Microsoft documentation for Visual Studio 2026. Record compatibility, editor commit constraints, SDK requirements and uncertainty in the comparison and model ADR. Treat the selection as provisional until local checks.

| Pending sections | Work |
| --- | --- |
| 2–3 | Extensibility research and read-only development environment assessment |
| 4–5 | Shared architecture diagrams, v1 inventory, language-independent fixtures and targeted tests |
| 6–10 | Project boundaries, lifecycle, editor, commands and explorer |
| 11–15 | Configuration, framework resolution, trust, response budgets and Visual Studio packaging |
| 16–17 | Isolated experiments and test strategy |
| 18–20 | Complete seven ADRs, 13B milestones, 13C validation plan and documentation index |
| 21–23 | Regression checks, exit criteria and implementation readiness decision |

On continuation, check the Git delta, reuse unchanged evidence, update this tracker and stop at the next phase boundary.
