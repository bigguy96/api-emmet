# 006 · Resolve profiles from minimal context

**Status** — Proposed for 13B pending host validation.

**Context and requirements** — SDK and traditional projects may share a file. The extension needs compatible output without executing project logic.

**Decision** — Gather approved literal context, ask profile/detect and confirm ambiguous or conflicting choices. Display dependencies.

**Alternatives and rationale** — Direct MSBuild evaluation increases trust risk. A second TFM map drifts. Transmitting whole XML may expose settings.

**Trade-offs and risks** — Some projects need manual selection. Active context APIs differ. Never infer compatibility when values are missing.

**Evidence and reconsideration** — [Detection design](../visual-studio-security-design.md#framework-detection) reflects Core and the tested net472 fixture. Revisit for a new target or if hierarchy properties prove unreliable.
