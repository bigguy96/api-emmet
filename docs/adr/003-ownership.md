# 003 · Own one solution session

**13B.1 refinement** — Windows job-list creation associated the process before execution in Visual Studio 18.13.2. Use that atomic association instead of a separate suspended launch and assignment. Forced disposable host exit ended the child. See the [foundation report](../visual-studio-foundation-report.md).

**Status** — Proposed for 13B pending host validation.

**Context and requirements** — Several IDE instances can edit unrelated solutions. Each needs responsive queries and private catalog state.

**Decision** — Start lazily per active solution epoch. Use private pipes, a job, explicit drain and reaping.

**Alternatives and rationale** — A machine service crosses trust boundaries. A child per document repeats parsing. A process kept across solution changes can retain stale authority.

**Trade-offs and risks** — Startup cost recurs on solution changes. Job assignment can fail. Require fail-closed startup and a host termination test.

**Evidence and reconsideration** — [Two-child tests](../visual-studio-feasibility-report.md) verified independent catalogs and EOF. Revisit if the shell hosts simultaneous solution contexts or blocks ownership.
