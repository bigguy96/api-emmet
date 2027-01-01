# Distribution validation matrix

Scope is the two [D2 artifacts](release-artifact-manifest.json). A pass applies to the listed setup.

| Area | Result | Evidence or boundary |
|---|---|---|
| Baseline | Pass | Prior hashes rechecked. Retained host results without repeating endurance. |
| Restore and audit | Pass with limits | [Audit](release-dependency-audit-report.md), npm lock unchanged, unlocked NuGet builds and later isolated locked restore |
| Paired backend | Pass | [Build comparison](release-build-reproducibility-report.md), 271/271, including templates, runtime and all first-party binaries |
| ZIP reproduction | Different | Content and metadata compared separately. Generated VS directory token, timestamps and Code order differ. |
| Registration and contents | Pass for archive checks | VS pkgdef, MEF, menu, identity, amd64 and Core Editor. Code activation, contributions, capabilities, ^1.96.0 and win32-x64. Both profiles and 23 shared notice files. |
| Exclusions | Pass within scan | Allowlist and stage checks plus text and first-party scan. No probe, tests, fixtures, package managers, maps, private key material, developer home paths or local configuration found. Vendor PDB references retained. |
| Installed VS | Conditional | [Servicing notes](release-installation-certification-report.md). Actual 0.4 → 0.5, removal and reinstall require experimental refresh. MEF discovery and unique completion observed. |
| Installed Code | Pass with limits | Previous 0.1, truncated upgrade rejected, forced same version, trusted and restricted, direct clean install, uninstall and reinstall. No genuine older version. |
| Lifecycle | Pass for sample | Separate simultaneous processes, independent aliases, crash/restart, closure and no orphans. No comprehensive grant migration test. |
| Portability | Partial | Spaces, Unicode, long copy, read-only files and PATH isolation. Same machine and drive. No clean machine, alternate user, drive or read-only ACL. |
| Storage | Partial | [Results](release-storage-validation-report.md). No real quota, full disk, mid-file failure or privileged file symlink. |
| Regression | Pass | 170 shared including contract, 33 Code, 102 adapter, zero failed or skipped, TLS and junction enabled, ten advanced consumers, lint and compilation passed. |
| CI | Pending | Local YAML and PowerShell parsing, underlying commands exercised. No hosted execution. |
| Release policy | Open | [Manual checks](release-manual-signoff-checklist.md), production HTTPS, DNS/private/proxy policy, redistribution, identity and signing. |

## Integrity controls

PowerShell test-distribution.ps1 used verified ZIP controls before and after mutations. For each host, 13 rejected cases comprised missing and modified executable, missing coreclr, missing and modified template, broken profile manifest, truncated ZIP, invalid relative path, duplicate name, conflicting case, wrong architecture, broken extension manifest and unexpected probe-named text. Reviewed failures indicated the expected invalid path, duplicate, archive or entry mismatch. No altered executable ran.

Separately called the shipped VS adapter's Installation.Verify on a disposable extracted copy. Positive controls passed before and after. Missing and modified inventory streams, missing or changed apphost, coreclr, legacy template and modern template manifest all failed closed (ten checks). The missing stream test supplied null directly. Discover checks for a missing resource before calling Verify. Installed VS uses an embedded inventory. Code does not enforce a comparable startup hash check. Its CLI rejected the truncated archive. Remaining corruptions were external verification tests, with no assertion that IDE installers reject each case. Unsigned records detect drift relative to a trusted copy. Replacing both record and package defeats that assurance.
