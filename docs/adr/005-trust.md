# 005 · Treat settings as requests

**Status** — Proposed for 13B pending host validation.

**Context and requirements** — Solution-controlled paths could start software or trigger external reads. Consent must be independent of configuration.

**Decision** — Private preferences, installation-only executable, explicit session activation, separate URL and pack approvals.

**Alternatives and rationale** — Implicit trust on solution open and importing editor settings automatically give configuration too much authority. A portable schema adds migration costs.

**Trade-offs and risks** — More prompts and no automatic sharing. Policy integration and path races need independent verification. Refuse uncertain privileged actions.

**Evidence and reconsideration** — [Security design](../visual-studio-security-design.md) compares Microsoft guidance with existing client controls. Revisit if a reliable host trust signal or managed policy becomes available.
