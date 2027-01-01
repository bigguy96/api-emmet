# Installation and servicing notes

**Required experimental Visual Studio step for these candidates.** Follow the [installation guide](visual-studio-installation-guide.md) on a disposable instance only. Close the isolated IDE after each install, upgrade or removal. With the same verified nonempty suffix, run the following in Developer PowerShell and wait for success before launching the suffix again.

~~~powershell
if ($suffix -notmatch '^ApiEmmet[A-Za-z0-9]+$') { throw 'Check experimental suffix' }
$p = Start-Process "$env:VSINSTALLDIR\Common7\IDE\devenv.exe" -ArgumentList "/RootSuffix $suffix /UpdateConfiguration" -Wait -PassThru
if ($p.ExitCode) { throw 'Configuration refresh failed' }
~~~

This supplemental step was discovered after packaging. Keep this note with the candidate. If commands still disagree with installation state, stop, check the installer log and the suffix's activity log and restore a known-good VSIX on that same target. Never reset a hive or manually remove caches.

## Visual Studio Community

VSIXInstaller help explicitly listed /rootSuffix. Used /quiet and explicit /instanceIds and /rootSuffix:ApiEmmet13C3 with no process shutdown flag. The default installer log confirmed success for the verified historical 0.4.0 (3F635F949B466CA531B984D43373F014940E108D40D426C0DD567632F31F6ECD) and upgrade to D2 0.5.0. Same ID, old folder replaced, one installed adapter with SHA-256 B57B18CB3FCAA8E4960AB9FDAA619A333657B7C2EE1B0090CB3ADD5A4393FB2D and 271 matching backend files in the suffix. No MSBuild deployment.

Command lookup failed after first-run prompts and a normal restart. Suffix refresh restored registration. The MEF scan listed the installed adapter. With PATH restricted to Windows and System32 and a temporary Unicode solution outside the repo, Status loaded the package without a backend. Load was disabled. Decline left no child. Explicit enable started the installed executable. Authorized Smart.yaml as smart, searched GetWidget and completed GetWid to GetWidget via Edit.CompleteWord. This checks editor integration without a development probe. Project detection was unresolved in this session. Explicit csharp-net10 produced a 1,949-character preview and reviewed ApiClient.cs and Widget.cs creation. Project automation and physical keys were outside this check.

The VS child remained alive throughout an independent Code lifecycle. Observed both children concurrently. Code's installed executable matched the common apphost hash. After Code stopped, VS retained GetWidget. Stopping only that VS child caused no automatic restart. Explicit Restart replaced it and browsing was disabled with the catalog cleared. Solution close and IDE quit left no child. No full cross-host grant permutation or process-kill stress claim.

Installer uninstall returned zero and removed the files. The enable command remained visible on ordinary restart, then disappeared after suffix refresh. Reinstall returned zero and matched the adapter and 271 files. Missing commands recurred before refresh. A command queried before package initialization appeared available. After refresh and Backend Status initialization, Enable was available, Load and Browse disabled, with no automatic child. Final removal and refresh returned zero. Nine checked source and specification files retained their hashes. A final empty process lookup returned shell status 1, independently rechecked as zero backends and no installed adapter. Existing host caches remain owned by VS.

## VS Code

See [Code guide](vscode-installation-guide.md). Used actual CLI VSIX installation in distinct user data and extensions directories with spaces and Ω. A separate test driver exercised the installed extension outside the repository. The trusted harness used the trust-disable test switch for the trusted branch. Restricted used the actual untrusted state. PATH omitted developer tools and DOTNET_ROOT pointed to an absent location. The machine still contained development software.

Historical 0.1.0 installed, an intentionally truncated upgrade failed and the prior ID remained registered. CLI --force replaced it with D2 at the same version. Checked one registry entry, new README and every backend digest. Also exercised direct fresh install for overlap. No historical version increase claimed. Trusted checks passed activation, both aliases, JSON/YAML, completion, expansion, native browsing and previews, combined and legacy DTOs, file conflicts and destination replacement, restart and crash recovery. Uninstall removed registration and preserved workspace tree and settings. Reinstalled payload matched. Restricted Mode blocked startup, expansion and DTO generation. Exit and final uninstall left no installed child. Driver cleanup removed its disposable test environment only after checks.

No real interrupted installer, in-use upgrade, command enumeration inside uninstalled Code, full preference migration, independent MEF cache eviction, custom pack grant migration or remote approval replay test. VS prior version was installed but never authorized. Code settings may explicitly repopulate trusted local sources. Test volatile grants and user-owned custom packs with meaningful old-version state before public servicing sign-off. No matching API Emmet tasks, services or startup entries in the Windows name/path check. No system-wide before/after inventory claim.
