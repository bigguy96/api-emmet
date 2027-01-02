# 14A governance assessment · 2027-01-01

**CONDITIONAL GO for Prompt 14B preparation.** All six assessment phases are complete. No governance proposal is approved. Do not publish, adopt a license, accept agreements or change network behavior on the strength of this report.

Started clean on feature/visual-studio-integration at 365437d7b33f08aa97b42652762268fc789b6cb1. Finished on the same commit with new documentation and a supplementary inventory only. The [frozen D2 record](release-artifact-manifest.json) still identifies its earlier build revision and overlay. No runtime, project, workflow, dependencies, archives or previous reports changed. No hosted workflow or installer runs. [Execution log](release-governance-progress.md).

## Decisions to review first

| Pending | Recommendation | Gate |
|---|---|---|
| D01–03 | Establish publication authority, then prefer Apache-2.0 plus separate permission for first-party rendered material | Employer, contributor, fixture and template rights |
| D04 | Retain all vendor notices, close or disposition seven nonshipping unknowns and review native terms | Redistribution approval |
| D05–06 | Local-only initial preview across CLI, Core and IDEs. Defer enterprise exceptions | Explicit approval of breaking URL behavior and migration |
| D07–08 | Pilot SDK selection and locked NuGet CI. Retain npm ci and reviewed update PRs | Reproduce publish graphs and approve controls |
| D09–11 | Private monitored reporting, lightweight rights declaration, build-specific privacy statement | Confirm owners, contact, support and actual data flows |
| D12–14 | Keep candidates internal pending host evidence, publisher authority and protected signing decisions | Separate release approval for exact deliverables |

See [all fourteen decisions](release-maintainer-decisions.md), [risk register](release-risk-register.md) and [14B backlog](release-14b-implementation-backlog.md). Risk estimates are 1 Critical, 16 High, 6 Medium, 0 Low. The Critical item is missing confirmation of authority. DIST-03 remains the confirmed Medium installer issue. A risk score alone does not establish a vulnerability.

## Evidence and conclusions

**A · Rights.** Two Git author labels and a source scan cannot establish licensing authority. Resolve employer obligations, externally sourced work and contributions before public grants. Apache-2.0 offers specific patent protections at higher notice cost than MIT. No license chosen. [Ownership checklist](release-ownership-checklist.md) · [license comparison](release-license-comparison.md).

**B · Distribution.** Compared 167 NuGet package/version records and 227 npm lock entries. Four embedded texts and two matching named agreements clarify six of thirteen missing fields. Seven remain explicitly unknown outside the shipped payload. Matched all 187 .NET 10.0.16 runtime-pack binaries and verified 23 common notices plus two Code notices. The two hosts share 14 NuGet libraries. Code adds vscode-jsonrpc. No legal clearance follows. Transfer and provider helpers can reproduce substantial template text. Exclude custom material and specifications from any output grant. [Inventory](release-license-inventory.json) · [license audit](release-third-party-license-audit.md) · [redistribution](release-redistribution-assessment.md) · [output analysis](release-generated-code-licensing.md) · [draft permission](drafts/generated-output.md).

**C · Dependencies.** CycloneDX 1.5 validation passed for the 20-component inventory with documented format constraints. Add per-host subjects, identifiers, relationships and hashes. Fresh advisory queries returned zero npm and NuGet findings. Runtime matched the latest 10.0 release in the retrieved vendor feed. Audit services cannot clear host installations. Require servicing and graph reviews. Action tags are mutable and hosted controls remain unverified. [SBOM results](release-sbom-validation-report.md) · [maintenance](release-dependency-governance.md) · [supply chain](release-supply-chain-security.md).

**D · Remote access.** CLI accepts HTTP and HTTPS. IDE flows require HTTPS and approval, but Code's modal shows only the origin. URL approval cannot enforce destination or proxy routing. A local-only preview would reduce exposure while preserving local generation. No changes made. [Threats](release-remote-security-threat-model.md) · [alternatives](release-remote-policy-options.md) · [implementation proposal](release-remote-security-implementation-plan.md).

**E · Data and participation.** No first-party AI, telemetry or ordinary generation package retrieval identified. Remote requests, settings, path disclosure and user files need accurate limits. Applications provide credentials. Proposed reporting and contribution processes have no active channel or imposed agreements. [Assessment](release-privacy-assessment.md) · [privacy draft](drafts/privacy.md) · [security draft](drafts/SECURITY.md) · [contribution draft](drafts/CONTRIBUTING.md).

**F · Validation handoff.** Retained [13C.3](release-distribution-report.md) results of 170 shared, 33 Code and 102 adapter tests, zero failures/skips, zero compiler warnings/errors and two reproducible backend builds. Rechecked historical logs and both inventory digests. Fresh archive verification matched 301 VS and 336 Code entries, including 271 identical backend files and 26 template files. No full regression, performance or installation retest. Close experimental registration, clean-machine, servicing migration, physical input, accessibility, HTTPS, storage and hosted CI gaps before advancing applicable release claims.
