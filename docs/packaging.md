
# Packaging API Emmet for VS Code

API Emmet 0.1.0 ships a platform-specific VSIX. The package includes the compiled extension, its JSON-RPC client, and a self-contained .NET 10 backend with the bundled Scriban templates. VS Code resolves the executable in the installed extension’s `backend/` directory. A machine-level `apiEmmet.backendPath` setting can override it for development or troubleshooting. [VS Code platform-specific extensions](https://code.visualstudio.com/api/working-with-extensions/publishing-extension#platformspecific-extensions) · [.NET publishing overview](https://learn.microsoft.com/en-us/dotnet/core/deploying/)

## Build a package

Use the .NET 10 SDK and Node.js 24 with npm on a build machine. Choose a build host from the same OS family as the target. The build host may cross-publish the other architecture in its family. An internet connection or populated package caches are required to restore build dependencies.

~~~powershell
pwsh -File extensions/vscode/scripts/package.ps1 -Target win32-x64
~~~

The same entry point works from other shells.

~~~sh
npm --prefix extensions/vscode run package -- --target linux-x64
~~~

The default command installs the locked npm graph with dependency install scripts off, cleans and builds the .NET solution, runs .NET and extension tests, runs ESLint, and builds the VSIX in an isolated staging directory. It publishes the server in Release mode with its matching runtime pack, validates the archive, and places it in the ignored `artifacts/vsix/` directory. Use `--skip-tests` or the PowerShell `-SkipTests` switch after a separate test gate has passed. The switch still compiles TypeScript, runs ESLint, publishes, and verifies the package.

| VSIX target | .NET runtime ID | Build host | Validation |
| --- | --- | --- | --- |
| `win32-x64` | `win-x64` | Windows | Package and isolated installation validated |
| `win32-arm64` | `win-arm64` | Windows | Configured, installation unverified |
| `linux-x64` | `linux-x64` | Linux | Configured, installation unverified |
| `linux-arm64` | `linux-arm64` | Linux | Configured, installation unverified |
| `darwin-x64` | `osx-x64` | macOS | Configured, installation unverified |
| `darwin-arm64` | `osx-arm64` | macOS | Configured, installation unverified |

## Inspect and validate

~~~sh
npm --prefix extensions/vscode run verify:vsix -- artifacts/vsix/api-emmet-0.1.0-win32-x64.vsix win32-x64
~~~

The verifier reads the VSIX entries and target metadata. It checks the JavaScript entry point, runtime identifier and included .NET framework, templates, and notice files. It rejects unexpected files and checks the executable mode on Unix. Staging and `.vscodeignore` exclude source, tests, samples, development tools, environment files, and symbols. The verifier prints the archive’s byte count, file count, and SHA-256 hash.

To run the Windows x64 installation validation after building the solution and extension, set `VS_CODE_EXECUTABLE` to the VS Code executable and run the following. Set `API_EMMET_TEST_REMOTE_URL` to an approved public HTTPS specification to include the remote test.

~~~sh
npm --prefix extensions/vscode run test:installed -- --vsix artifacts/vsix/api-emmet-0.1.0-win32-x64.vsix
~~~

The package keeps the official runtime and dependency notices. Where a NuGet archive declares a license without including its text, a snapshot from the package’s recorded upstream commit supplies it. Update the snapshot map and provenance when updating those packages. The repository has no project license on file, so the local VSIX has no project license declaration. Its existing publisher identifier is `api-emmet`. [License provenance](../extensions/vscode/scripts/licenses/sources.json)

The shared runtime and managed assemblies account for most of the size. Trimming, compression changes, and single-file publishing would require packaging and runtime tests across all targets. Scriban and OpenAPI dependencies warrant particular attention because they use runtime object access.

## Continuous integration

The [workflow](../.github/workflows/vscode-packages.yml) runs the Windows validation gate, then builds the six target VSIX files on the corresponding OS families. It uploads workflow artifacts with read-only repository permissions. Marketplace publication, signing, and GitHub releases are outside the workflow.
