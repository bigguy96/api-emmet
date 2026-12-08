
# API Emmet 0.1.0 packaging validation

## Readiness

Reviewed the repository development instructions, implementation plan, protocol and server guides, and the three validation reports. No unresolved critical or high-priority defect was identified in those phases. The release retains protocol version 1 and the existing C# generation behavior. [Core validation](validation-report.md) · [VS Code validation](vscode-validation-report.md) · [API compatibility](api-compatibility-report.md)

The project retains the existing `api-emmet` identifier. The repository has no project license file, so the VSIX omits a project license declaration. It includes the upstream license and notice material for the bundled dependencies. The package uses the verified npm lockfile. A scoped `minimatch` override addresses advisories in the packaging tool’s dependency chain. The packaging tool is a build dependency. [Packaging notice provenance](../extensions/vscode/scripts/licenses/sources.json) · [Glob advisory](https://github.com/advisories/GHSA-c859-jr93-m5j4)

## Windows x64 artifact

| Property | Result |
| --- | --- |
| Local path | `artifacts/vsix/api-emmet-0.1.0-win32-x64.vsix` |
| Size | 39,549,076 bytes, about 37.72 MiB |
| Archive entries | 309 files |
| SHA-256 | `4c11a83e16973e71f58b7886e75d88a5000c7f3cd98f2216a5c739713ec34fbb` |
| Tools and runtime | VSCE 4.1.1, self-contained .NET 10.0.15 |

The archive validator inspects the VSIX target, production files, .NET host and assemblies, and the three Scriban templates. Local processing uses the self-contained host. The package layout retains separate binaries and runtime files to keep the deployment straightforward to inspect. The bundled .NET runtime accounts for most of the archive. Potential size changes include runtime assembly trimming, excluding optional culture resources after assessing localization requirements, and evaluating single-file publishing with template and runtime compatibility tests.

All 309 entry contents and file attributes matched between the installed test archive and the final artifact. Their archive-level checksums differed.

## Executed builds and tests

| Check | Result |
| --- | --- |
| Clean solution build | Passed with zero warnings and errors using .NET SDK 10.0.404. |
| .NET suite | 117 passed, zero failures and skips. |
| Extension suite | 19 passed, including the approved public HTTPS regression. TypeScript and ESLint passed. |
| VS Code Development Host | Trusted, Restricted Mode, and API compatibility profiles passed using VS Code 1.149.0. |
| npm dependency audit | Zero advisories after resolving the packaging tool's dependency to the patched version. |
| Automation configuration | PowerShell syntax and the workflow target mapping passed local checks. The GitHub-hosted workflow was not run. |

The initial packaging run produced an archive but stopped before placing it at the final path because the verifier never started reading ZIP entries. The verifier now starts the reader and checks the README and changelog names as emitted by VSCE. The packaging rerun passed after the clean build and test gate. The first installation probe also exposed an npm working-directory discrepancy, which was corrected by resolving relative paths from the calling directory.

## Isolated installation

The installed check uses a temporary profile, extension directory, and workspace outside the repository. The test workspace contains live SampleApi JSON, captured from its running development endpoint, and the unrelated Archive Tree OpenAPI YAML fixture. The installed VS Code process runs with `dotnet` absent from PATH and .NET root variables pointing to an empty location. The machine's shared .NET installation is still present. A machine with no installed .NET SDK or runtime was unavailable.

| Check | Result |
| --- | --- |
| CLI install and activation | Automated pass. VS Code installed the local VSIX into its isolated extension directory and activated version 0.1.0 outside the source repository. |
| Bundled backend and local specs | Automated pass. The installed extension started the Windows app host while `dotnet` was unavailable on PATH. It loaded SampleApi JSON and Archive Tree YAML under separate aliases. |
| Browse, inspect, complete, and expand | Automated pass. Native QuickPick commands opened endpoint details. Completions resolved operations for both aliases and expanded the inline and service templates. |
| Template discovery and HTTPS authorization | Automated pass. The shipped template catalog contained both templates. The packaged client rejected an unapproved download and loaded the public fixture after approval. The actual consent dialog was outside this test. |
| Restart, editor shutdown, and uninstall | Automated pass. Restart replaced the backend PID, the old process exited, closing the editor left no process from the isolated installation, and CLI uninstall removed the extension from the installed list. |
| Workspace Trust | Automated pass. The Restricted Mode profile started no API Emmet backend and left the C# buffer unchanged when expansion was requested. |
| Clean machine without .NET | Skipped. The isolation test removed `dotnet` from PATH but the host machine retains its SDK and shared runtime. |

## Remaining checks

Physical shortcuts, preview confirmation, and the interactive remote approval dialog still require manual verification. Runtime testing on Windows ARM64, Linux, and macOS, executable mode at installation on Unix, and verification against VS Code 1.96 remain open. The other VSIX targets are configured in the packaging script and workflow, and their installation support has not been established.

The build produces local packages and workflow artifacts. It does not publish to the Marketplace or create a GitHub release. See [installation](installation.md), [packaging](packaging.md), and the [release checklist](release-checklist.md).
