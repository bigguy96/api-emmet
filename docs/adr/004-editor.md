# 004 · Separate suggestion and expansion

**Status** — Proposed for 13B pending host validation.

**Context and requirements** — Commit runs on the UI thread. Generation may require interactive choices and users expect normal Tab and Undo.

**Decision** — Let native completion insert abbreviation text. Use a separately invoked guarded command for asynchronous expansion.

**Alternatives and rationale** — Blocking commit stalls editing. A fire-and-forget edit can land in another buffer. Global key interception breaks other providers.

**Trade-offs and risks** — An extra command costs a keystroke. C# completion may compete for the span. Retain explicit expansion even when suggestions are disabled.

**Evidence and reconsideration** — [Commit API and design](../visual-studio-editor-integration.md) establish thread constraints. Revisit after host tests prove atomic precomputed replacement and native key compatibility.
