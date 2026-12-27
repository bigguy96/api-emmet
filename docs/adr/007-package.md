# 007 · Ship a separate x64 Visual Studio artifact

**Status** — Proposed for 13B pending host validation.

**Context and requirements** — A clean machine needs a private backend, templates and notices independent of the checkout.

**Decision** — Classic VSIX with Framework adapter, amd64 target and self-contained win-x64 server payload.

**Alternatives and rationale** — A global runtime requirement adds deployment failures. Borrowing the installed VS Code backend couples updates. Universal architecture staging complicates validation.

**Trade-offs and risks** — Larger archive and runtime servicing burden. SDK asset discovery, minimum API, signing and redistribution require release checks.

**Evidence and reconsideration** — [Packaging design](../visual-studio-packaging-design.md) uses the schema and previously verified backend payload. Revisit after Exp installation, new SDK dependencies or ARM64 demand.
