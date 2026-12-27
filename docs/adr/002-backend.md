# 002 · Reuse the v1 server

**Status** — Accepted for v1.

**Context and requirements** — A Framework adapter must generate modern and legacy clients using the same interpretation as the CLI.

**Decision** — Use the existing private stdio server for all discovery and generation. Keep request types local to the adapter.

**Alternatives and rationale** — Loading .NET 10 in the shell is incompatible with the chosen runtime. CLI invocation per request loses the catalog. Reimplementing projection would diverge.

**Trade-offs and risks** — Separate deployment adds framing and version risks. Negotiate flags and enforce limits.

**Evidence and reconsideration** — The [v1 fixture](../../tests/ApiEmmet.UnitTests/Fixtures/protocol-v1.json) passed two harnesses. Revisit on an incompatible contract or a second managed client.
