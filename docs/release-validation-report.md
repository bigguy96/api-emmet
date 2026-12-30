# Release validation | Prompt 13C.1

**CONDITIONAL GO for 13C.2 only.** Independent host validation may proceed in an isolated experimental environment with synthetic local inputs, separately approved loopback HTTPS and new private output directories. Keep explicit preview, catalog consent, editor revalidation and create-new file review. Leave Tab expansion disabled. No distribution clearance.

## State and results

Started clean on feature/visual-studio-integration at d29867a. Finished A–F on the same commit with unstaged implementation, validation and documentation changes. No commits, deployments, certificate store changes, publication or signing. VS 0.5.0 and VS Code 0.1.0 retain their versions. Use archive digests to distinguish candidates.

| Component | Prior pass | Current pass | Failed | Skipped |
| --- | ---: | ---: | ---: | ---: |
| Shared engine, CLI, RPC and integration | 168 | 170 | 0 | 0 |
| VS Code | 27 | 33 | 0 | 0 |
| VS adapter | 97 | 100 | 0 | 0 |
| Total | 292 | 303 | 0 | 0 |

Sequential solution build, tests, TypeScript compile, ESLint, desktop rebuild, probe rebuild, adapter suite and independent consumers succeeded. No compiler warnings or errors. Loopback HTTPS and junction branches ran. npm emitted a deprecated development preset notice. After the package-only fix the entire affected adapter suite passed again. No duplicate passes counted.

The [register](release-defect-register.md) closes six findings, three High including a dependency advisory finding and three Medium. Open confirmed defects by severity are Critical 0, High 0, Medium 0 and Low 0. Routing policy and unverified infrastructure remain separate release constraints.

- [Evidence matrix](release-validation-matrix.md) covers the reused historical and current checks, including full CLI source digest agreement through both transports, selected dependencies and DTO scaffold modes. Compiled 34 independent generated projects. Six generated loopbacks and two checked-in SampleApi consumers passed. Runtime scope is narrower than the compilation matrix.
- [Security review](release-security-audit.md) records denial, TLS errors, timeout, revocation, redaction and filesystem results. The explicit CLI overwrite switch and VS Code replacement confirmation remain available. Visual Studio never overwrites. No confirmed real credential exposure. RC-06 caught a local build path before delivery.
- [Reliability](release-reliability-report.md) and [performance](release-performance-report.md) record 499 cycles over 15 min 1 s, zero pending after unload and verified child exits. No reproduced contention timeout. Child working set median 75.10 MiB. Test-runner handles fluctuated upward overall. Trace longer sessions. On the last run larger batch and creation medians were 58.53 and 421.28 ms against prior 53.08 and 424.07. Three concurrent starts finished within 710 ms on that run and 1,251 ms on the preceding run. Historical native 63/66 ms median/P95 was not remeasured.
- [Dependency audit](release-dependency-audit.md) found 12 advisories affecting the same older SDK transitive reference in two projects. Both resolved to MessagePack 2.5.307 after remediation. No remaining matches in the checked NuGet and npm reports. Preserve the [execution record](release-validation-progress.md) for follow-up.

## Final local artifacts

Both Windows x64 packages passed their existing verification scripts and matched all 271 staged backend SHA-256 entries independently. VS Code packaging used --skip-tests after the sequential suite. It still ran compilation, lint, locked installation and archive validation. No deployed test driver, fixture certificate, test trust configuration or local first-party build paths found. Three external dependencies contain upstream CI paths. The framework contains the standard CustomRootTrust enum. Neither indicates test code inclusion.

| Unsigned package under artifacts | Entries | Bytes | SHA-256 |
| --- | ---: | ---: | --- |
| visualstudio/ApiEmmet.VisualStudio-advanced-customization-win-x64.vsix | 300 | 88,335,443 | BED488DC35A9382446862CD48F03F8C378A46B09D7DD809B52A272F9CA35F303 |
| vsix/api-emmet-0.1.0-win32-x64.vsix | 336 | 39,680,755 | 0EE62A662F4A055672044C0071191390162C0C761BD4DA30250619004C20D409 |

## Restrictions and handoff

1. In 13C.2 verify live host builds, physical input, accessibility, simultaneous IDEs, abrupt IDE exit and stale-document protection. This run killed only a disposable surrogate owner. Keep prior host observations separate. Verify automatic project inclusion manually.
2. Obtain maintainer direction for DNS, private destinations and proxy enforcement before unrestricted HTTPS use. Require isolated quota and symbolic-link testing before broader filesystem assurances. No real disk exhaustion, mid-flush partial output or job-assignment failure was demonstrated.
3. Leave clean installation, upgrade and uninstall for 13C.3. Resolve project license, third-party redistribution, publisher verification and signing before public distribution. No release authorization is implied.
