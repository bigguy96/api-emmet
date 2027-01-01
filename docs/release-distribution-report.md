# 13C.3 · Windows x64 distribution decision

**CONDITIONAL GO for independent Prompt 14 preparation.** Keep both candidates internal. No clean-machine certification or authority to publish. One Medium experimental registration issue remains open. No confirmed unresolved High or Critical packaging findings.

Started clean on feature/visual-studio-integration at ad36e4acba3dfed56ba85bb489c0d5b873b4b34c. Ended on the same branch and commit with uncommitted packaging, verification, test harness, workflow and documentation changes. No runtime generation, authorization or editor logic changes. No signature, tag, commit, deployment to a primary IDE or publication. Phases A–G completed to the limits below. The [tracker](release-distribution-progress.md) records execution and resume steps.

## Frozen D2 candidates

Both files are under `artifacts/distribution/`. Keep the [servicing note](release-installation-certification-report.md) with the packages. Check against the [manifest](release-artifact-manifest.json) from a trusted channel.

| File | Version | Bytes | Entries | SHA-256 |
|---|---|---:|---:|---|
| ApiEmmet.VisualStudio-advanced-customization-win-x64.vsix | 0.5.0 | 38,623,609 | 301 | 9F80BBC9619775EE6F383B36344F13546DE18A43B79E4FAC8DA7F26860EACE29 |
| api-emmet-0.1.0-win32-x64.vsix | 0.1.0 | 39,681,479 | 336 | 221BEF27CEFA71727FD415021600423D637C44192C62314A41DA7E48D090EEE1 |

Historical controls rechecked before and after work under artifacts/visualstudio and artifacts/vsix. VS 300 entries, 88,336,467 bytes, B224CB54AA57201E2B77040B52F9FFF682B8BA7E82D4FDA395BA45BB5965FBED. Code 336 entries, 39,681,057 bytes, 11AE7F2BBE640A28B1E8BEDF2858B935EFBC74CBF42C626EB1FCA27BF9A8EC6B. The earlier [host evidence](release-host-validation-report.md) retains 34 consumer compilations, six loopbacks, 30 minutes with one backend, 2,222 rounds and automatic completion median/P95 of 63/74 ms. No prior confirmed host defects were open. No repeated endurance test.

## Environment and results

Windows 11 Pro 10.0.26300 x64, NTFS, 164,946,649,088 bytes free at assessment. Community 2026 18.13.12514.329, VSSDK component 18.13.12501.278, SDK references 17.14.40265, BuildTools 17.14.2094, desktop MSBuild 18.13.2.60702. Code 1.151.1, Node 22.22.0, npm 10.9.4. SDKs 10.0.405 and 11.0.101. .NET, ASP.NET and Windows Desktop runtimes 10.0.16 and 11.0.1. Framework reference packs 4.0, 4.5–4.5.2, 4.6–4.6.2, 4.7.1, 4.7.2 and 4.8. No available authorized VM, Windows Sandbox, disposable account, alternate volume or quota environment. Only disposable profiles on a development machine. See [support boundaries](release-support-matrix.md).

- **Builds and dependencies.** Two independent checkouts with the same hashed build inputs. npm ci and NuGet restores passed. minimatch 11.0.33 resolved. Fresh npm and NuGet reports found no advisories. Locked restore feasibility passed separately. [Audit and licensing](release-dependency-audit-report.md), [graph](release-dependencies.json) and [runtime SBOM](release-runtime.cdx.json).
- **Identity.** One self-contained win-x64 stage per build. Both archives and both builds matched all 271 backend files, inventory SHA-256 5BB7C4ED5A5C3125E0B2364D26F14FBF73E436C4270AEA323370B786D1B56986. Independent ZIP hashes differed due to generated VS installer directories, timestamps and Code ordering. [Reproduction](release-build-reproducibility-report.md).
- **Final regression.** Shared build, desktop adapter build, TypeScript and ESLint passed. 170 shared/CLI/server including JSON-RPC, 33 Code and 102 adapter tests passed, 305 unique, zero failed or skipped. TLS fixtures and real junction exercised. Ten targeted advanced consumer compilations passed. Zero compiler warnings or errors. Separate npm deprecation recorded. Local workflow YAML and embedded PowerShell parsed. Hosted Actions pending.
- **Host checks.** Genuine VS 0.4.0 upgrade, removal and reinstall exercised. Explicit experimental configuration refresh required. Code same-version replacement, failed truncated package, uninstall, direct install and restricted reinstall passed. Both ran concurrently, recovered from controlled child exits and left no observed orphan. Spaces, Unicode, long paths, PATH isolation and read-only extracted files exercised. See [installation results](release-installation-certification-report.md) and [finding DIST-03](release-distribution-defect-register.md).
- **Integrity and storage.** All 26 corrupted ZIP copies and ten direct inventory cases rejected. Final two controls verified again after copying. Code lacks the equivalent VS runtime inventory check. Hashes do not authenticate a publisher. Real ACL, junction, read-only, locking, cancellation, concurrent and abrupt-owner cases exercised. [Storage gaps](release-storage-validation-report.md) and [matrix](release-distribution-validation-matrix.md).

## Before public distribution

1. Reproduce installation and servicing in clean Windows x64, verify prerequisites, preferences, grants and MEF removal, close DIST-03 and update the bundled guide. Rebuild and recertify any changed package. Check hosted CI and remaining real storage failures on controlled infrastructure.
2. Complete [manual sign-off](release-manual-signoff-checklist.md) for physical keyboard, full snippet navigation, native confirmations, screen reader, high contrast, scaling and visual focus. Successful trusted production VS HTTPS loading remains unverified. Keep remote use restricted until the maintainer decides DNS, private-network and proxy policy.
3. Review licensing, redistribution, publisher identity, signing, advisory freshness and provenance. Repeat final verification after any authorized signing. No automatic publication.
