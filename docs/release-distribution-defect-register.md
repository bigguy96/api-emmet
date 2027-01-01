# Distribution findings · 13C.3

Common reproduction environment for every row is Windows 11 Pro x64, Community 18.13.12514.329 and Code 1.151.1 at ad36e4acba3dfed56ba85bb489c0d5b873b4b34c plus the [recorded D2 overlay](release-artifact-manifest.json). Controls are the historical VS 0.5.0 and Code 0.1.0 archives unless otherwise stated. Infrastructure and policy gaps are tracked in the matrix.

## DIST-01 · Medium · both hosts · resolved

Compare every historical backend file by hash. Expected one publication. Observed three differing first-party binaries out of 271 because pipelines published separately with different revision and build metadata. Users could not verify a single common payload. This weakened provenance evidence without establishing substitution. Added opt-in canonical reuse and a full two-archive inventory gate. D1 and D2 both match the same backend digest across hosts. Independent standalone packaging remains available and requires separate verification.

## DIST-02 · Medium · both packages · resolved for paired builds

Review the old archive verification rules and compare a case-variant path with its original. Expected unambiguous paths, exact IDs and traceable contents. Code keyed names case-sensitively, VS accepted an ID prefix, and there was no paired digest record. Ambiguity on Windows could hide mistakes in validation. No compromised distribution observed. Tightened identity and Code registration checks, added exact path/hash comparison and case-folded duplicate rejection. Both controls and all 26 negative cases behaved as expected. The original VS package also lacked an installation guide. It now has a required guide entry. See DIST-03 for the additional servicing step discovered afterward. External hashes need a trusted channel.

## DIST-03 · Medium · VS 0.5.0 · mitigated, open

Install 0.4.0 in a new suffix, upgrade to 0.5.0 before first launch, then remove and reinstall with the suffix closed. Expect command registration to follow files after restart. VSIXInstaller succeeded but commands were absent after upgrade and reinstall and an enabled command persisted after removal. Restart alone failed. The experimental command cache was out of sync with the package files. The reason automatic refresh missed the target remains unconfirmed. Users may see missing or stale actions. No unauthorized launch, file loss or grant restoration observed. No evidence for the primary instance.

**Mitigation** is the [suffix-only configuration refresh](release-installation-certification-report.md). Verified restored menu, activation, editor completion, generation and denial on reinstall. Verified stale command disappearance after refresh on removal. Added servicing instructions alongside the frozen packages and to the workflow. Fold this into bundled instructions on the next build, repeat the installer cycle on clean Windows and confirm command and MEF removal. Do not claim seamless servicing. No cache deletions or host code changes.

Open confirmed findings by severity are zero Critical, zero High, one Medium and zero Low. Unexecuted configurations remain unverified.
