# Reproducing the paired builds

On 2027-01-01 D1 and D2 were separate local git clone --local --no-hardlinks checkouts of ad36e4acba3dfed56ba85bb489c0d5b873b4b34c. Neither inherited bin, obj, node_modules or a previous stage. Global package caches remained. The build overlay in [the manifest](release-artifact-manifest.json) comprises CHANGELOG, VS guide, VS adapter project and verifier, Code README, pack.mjs, publication.mjs and verify-vsix.mjs. The additional archive-files, distribution and test-installed script hashes describe post-build validation in D2. Later reports, CI and independent checks are outside build inputs. Preserve exact file bytes including line endings. Both managed assemblies report 1.0.0+ad36e4acba3dfed56ba85bb489c0d5b873b4b34c. A standalone Git status attempt under a different build identity rejected clone ownership. Verified revisions from the clone owner without changing global trust.

## Paired procedure

Use fresh roots, Developer PowerShell 7, SDK supporting net10.0 (selected 11.0.101), VS extension development workload, Framework 4.7.2 references, desktop MSBuild, Node 22.22.0 and npm 10.9.4. Stop on failure. Do not run these build commands over preserved controls. Use the same commit plus overlay in each root. A clean checkout of a later commit will embed a different revision.

~~~powershell
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$project = 'extensions/visualstudio/src/ApiEmmet.VisualStudio/ApiEmmet.VisualStudio.csproj'
$env:MSBUILD_VERSION = (Get-Item (Get-Command MSBuild.exe).Source).VersionInfo.FileVersion
$env:NPM_VERSION = npm.cmd --version
node extensions/visualstudio/packaging/stage.mjs
MSBuild.exe $project /restore /t:Rebuild /p:Configuration=Release /p:DeployExtension=false
& extensions/visualstudio/packaging/verify.ps1 -Configuration Release
npm.cmd --prefix extensions/vscode run package -- --target win32-x64 --skip-tests --canonical
node extensions/vscode/scripts/distribution.mjs
~~~

Use the optional prior checkout path argument to distribution.mjs for content comparison. Run dependency-inventory.mjs after restoring all eleven projects. Run the sequential test gate separately. Stage uses a fresh artifacts path, path mapping and no debug symbols. The VS adapter uses deterministic compilation. Code copies that stage's backend and notices, checks the embedded inventory input and installs its production dependency separately. Standalone packaging still publishes independently. Always restage after source changes. Never mix stages across revisions.

| Build | VS SHA-256 | Code SHA-256 |
|---|---|---|
| D1 | 2BCF3B209B8EF0296ECC0228190E7C302A8CE5CD83A1035D7A542711931DE1B8 | E1B77830E627093FEA97F33C921938F635C82D13B8CCE0C006D737E3E4D9A5EA |
| D2 | 9F80BBC9619775EE6F383B36344F13546DE18A43B79E4FAC8DA7F26860EACE29 | 221BEF27CEFA71727FD415021600423D637C44192C62314A41DA7E48D090EEE1 |

**Payload reproducibility passed.** The same sorted lowercase SHA-256, space, relative path lines joined by LF without trailing newline hash to 5BB7C4ED5A5C3125E0B2364D26F14FBF73E436C4270AEA323370B786D1B56986. The embedded VS BackendInventory matches. All 271 backend files, 26 template files including manifests, 23 notice files, first-party binaries, adapter, extension manifests and JS matched between builds. No excluded backend paths. The historical three-file drift is gone. No binary rewriting.

**Archives differ.** D1 VS 38,623,606 bytes and D2 38,623,609. Same order, 301 different ZIP DOS times. Only manifest.json and catalog.json differed. Replacing the generated installation directory token in memory made both textual comparisons equal. Both Code archives were 39,681,479 bytes with identical 336 contents, changed ordering and 88 different DOS timestamps. Do not infer archive reproducibility or signing from payload identity. Vendor apphost and createdump carry upstream PDB path strings. No local developer paths found in scanned first-party output. No PDB files included.

## CI

The existing cross-target workflow remains. Manual distribution job gates on validation, requires the extension build component, uses read-only contents and disabled persisted Git credentials, checks audits, builds both packages, verifies hashes and retains the paired bundle for 14 days. Existing action major tags remain mutable. Review immutable pins and runner SDK/workload availability before release. Locally parsed YAML and PowerShell and exercised underlying build commands. Hosted execution, runner differences, conditional fixture setup on CI and hosted retention remain unverified. No publication step.
