# Visual Studio 2026 readiness · 2026-12-27

## 13A update · 2026-12-27

**CONDITIONAL GO for 13B.** Start with the headless v1 client and an isolated VSSDK host probe. Validate MEF participation, guarded edits, trust, package loading and process containment before enabling them. See [feasibility](visual-studio-feasibility-report.md) and [architecture](visual-studio-architecture.md). The original assessment follows.

**CONDITIONAL GO for starting integration.** The [validation report](comprehensive-validation-report.md) establishes a working engine and transport, real target compilation, a Windows runtime comparison and a packaged second-process deployment in VS Code. No open critical or high defect blocks a new client. Visual Studio itself has not been implemented or tested.

## Proposed host design

1. Build a thin Visual Studio adapter for settings, solution trust, project target selection, cancellation, completions, previews and undo. Keep VS Code commands, Quick Picks, settings, workspace paths, Tab handling and editor APIs in the existing client.
2. Launch the private self-contained server for the host architecture. Use one bounded lifecycle per solution context, redirect streams separately, negotiate v1 and verify the remote policy before loading. On solution close cancel outstanding requests, shut down and reap the process. After failure rebuild the catalog from authorized sources. Do not retry writes with unknown outcomes.
3. Use the existing [protocol](json-rpc-protocol.md) for aliases, paged discovery, suggestions, DTO dependencies, auth metadata, media types, profiles and pack selection. Reuse Core through the server. Keep template and OpenAPI interpretation there. Never forward application credentials. Ask for explicit trust before loading custom paths.
4. Capture buffer identity, revision and selection before awaiting work. Discard superseded results. Apply the chosen edit as one undo action. Preflight files before writing and surface structured diagnostics without recording source, generated text or secrets.

## Conditions for shipping a second adapter

- Freeze representative v1 exchanges and test older peers, absent capabilities, cancellation races and response budgets against both clients. No breaking protocol change is required to start. Consider additive response limits and more precise combined-generation capabilities after measurement.
- Verify packaging, signing, project licensing, install, update, process cleanup and host-specific trust in the actual target environment. Reuse the backend publishing strategy. The VS Code archive is specific to VS Code.
- Check actual IntelliSense interaction, linked and multi-target projects, unsaved buffers and large-solution performance. Retain a manual target override. Restrict packs to trusted sources and document the runtime differences in the [framework matrix](framework-validation-report.md).

The [debt register](technical-debt-register.md) prioritizes contract drift, memory, code organization and tooling. No new IDE abstraction or extension was added.
