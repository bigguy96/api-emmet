# 13C.3 distribution progress

## Execution log · A through G

Started clean at ad36e4acba3dfed56ba85bb489c0d5b873b4b34c on feature/visual-studio-integration. Reviewed AGENTS, 13C.1–2, workflow, packaging, security and storage. Prior VS B224CB54 and Code 11AE7F2B verified and reserved as historical controls. Retained 170 + 33 + 102 tests, six loopbacks, 34 consumers, 2,222 rounds and 63/74 ms automatic completion. Windows 11 Pro x64 development machine, VS 18.13.12514.329 Community and Code 1.151.1. No authorized clean machine identified. Use isolated builds and profiles only. No sign-off for physical keys, accessibility or trusted production HTTPS. Next restore locked npm dependencies, review NuGet graphs and stage one publication per build.
D1 and D2 are independent local clones. D1 npm ci, both npm audits and five dotnet package list vulnerability reports succeeded with no findings. Lock unchanged, minimatch 11.0.33. No VM or quota volume. Phase B active. Overlay packaging, guide and changelog changes before staging.
B built Release D1 and D2 with stage.mjs, desktop MSBuild Rebuild DeployExtension=false, verify.ps1 and npm run package -- --target win32-x64 --canonical --skip-tests. D2 9F80BBC9 / 221BEF27 selected. C/D active. Verified historical 0.4 installed via VSIXInstaller /rootSuffix:ApiEmmet13C3 (exit 0, default log). G sequential checks started in D2.
C/D VS upgraded 0.4 to 0.5. First-use command lookup failed after restart. Suffix-only /UpdateConfiguration restored Tools and consent flow. Code CLI previous, failed truncation, forced replacement, trusted, uninstall, reinstall restricted and removal passed. G 170+33+102 pass, 10 consumers. E locked/read-only safe, symlink privilege absent. F inventory generated.
D GetWid completed to GetWidget. Both installed backends overlapped. VS retained catalog, explicit restart after crash, shutdown and removal passed. Nine fixtures unchanged. Stale command after removal requires suffix refresh. E 26 archive negatives, 10 adapter negatives, 234-character read-only-file copy and positive controls passed. F 11 locked restores feasible in D1, inventory and runtime BOM written, CI YAML and shell parsed.

## Final checkpoint · 2027-01-01

A–G complete within available infrastructure. [Conditional decision and exact artifact IDs](release-distribution-report.md). D2 copied byte-for-byte to artifacts/distribution. Both controls, all overlay hashes, syntax checks and git diff --check passed. Reinstall reproduced DIST-03, refresh and Status confirmed denial, final uninstall and suffix refresh succeeded. No installed test adapter or backend left running. No automatic reset, publication or source control operation.

Changed the VS project and verifier, Code pack, verification and installed test scripts, added publication, archive, inventory and corruption tools, updated the workflow, READMEs, changelog, plans, security, filesystem and test guidance. Reports, installation notes, two guides and three JSON records are in docs. Uncommitted on the starting revision. Raw local logs remain ignored under artifacts/D1 and D2. Never upload raw diagnostic logs with user paths.

Regression sequence in D2 used dotnet build, dotnet test --no-build, fixture build, npm run lint and npm test with the isolated TLS fixture, dotnet test for the adapter with a fresh junction, then verify-consumers.ps1 -Advanced. See [testing strategy](visual-studio-testing-strategy.md) for fixture setup. npm run test:installed accepted --vsix and --previous for the isolated same-version exercise. The overlap run used only --vsix.

## Resume without rebuilding

Use Node 22.22 with locked Code development dependencies installed. Check the trusted manifest and the copies below. Stop on any mismatch.

~~~powershell
git status -sb
foreach ($file in Get-ChildItem artifacts/distribution/*.vsix) {
    node extensions/vscode/scripts/verify-distribution.mjs docs/release-artifact-manifest.json $file.FullName
    if ($LASTEXITCODE) { throw 'Archive verification failed' }
}
~~~

No outstanding local permission request. Resume [open checks](release-distribution-validation-matrix.md) with authorized clean-machine, storage and accessibility infrastructure. Hosted CI, remote policy, licensing, signing and publisher approval remain outstanding. Keep [servicing instructions](release-installation-certification-report.md) with the VSIX.
