# Visual Studio VSIX design

[Paired Release builds](release-build-reproducibility-report.md) use the existing stage for both hosts. Check the embedded backend inventory, extension guide and exact package identifier. Follow the [experimental installer refresh](release-installation-certification-report.md) during servicing.

The [0.3.0 completion build](visual-studio-completion-report.md) adds a production MEF asset and option-page registration to the package. The verifier checks both. Roslyn comes from the shell at runtime. The driver project stays outside the production package.

> Internal 0.2.0 produces artifacts/visualstudio/ApiEmmet.VisualStudio-mvp-win-x64.vsix. The [MVP report](visual-studio-mvp-report.md) records the verified instance, SHA-256 and limitations. Use the [build instructions](../extensions/visualstudio/README.md) for current commands.

## Prompt 13B.1 · Windows x64 foundation

The actual development manifest uses [18.0,) for both Community and CoreEditor, restricting this experimental build to the intended 2026 API family or later. The compile references remain 17.14. The tested project uses UseCodebase, explicit VSIXSourceItem payloads and a single VsPackage asset. The probe alone includes a MEF asset. See [verification](../extensions/visualstudio/README.md).

The original 13A assessment follows.

## Target and compatibility

Use a classic C# VSIX project with source.extension.vsixmanifest, VSCT, generated pkgdef and assets Microsoft.VisualStudio.VsPackage and Microsoft.VisualStudio.MefComponent referencing the adapter output. Validate registration of both assets in one assembly. Use [VSIX schema 2.0](https://learn.microsoft.com/en-us/visualstudio/extensibility/vsix-extension-schema-2-0-reference?view=visualstudio) and the [SDK baseline](visual-studio-development-setup.md). The installation fragment below is a proposal, not a built manifest.

~~~xml
<Installation>
  <InstallationTarget Id="Microsoft.VisualStudio.Community" Version="[17.14,)">
    <ProductArchitecture>amd64</ProductArchitecture>
  </InstallationTarget>
</Installation>
~~~

Community covers Professional and Enterprise by SKU inheritance. The [2026 compatibility model](https://learn.microsoft.com/en-us/visualstudio/extensibility/visualstudio-extensibility/how-it-works/models/vssdk-and-compatibility?view=visualstudio) checks the minimum API level. This floor also allows 2022 17.14. The initial validation target is 2026 x64 only. If distribution must exclude 2022, review a higher minimum before release. Declare 18.12 minimum if using its new APIs. Check generated CoreEditor prerequisite, C# editor component availability, Framework runtime and SKU eligibility on the test instance. ARM64 requires its own arm64 target, win-arm64 backend, native dependency and host tests.

## Build and verification

1. Publish the same server project as the [VS Code pipeline](packaging.md) with dotnet publish src/ApiEmmet.Server -c Release -r win-x64 --self-contained true -o artifacts/visualstudio/stage/backend into a clean isolated stage. Avoid trimming and single-file changes. Include runtime, managed dependencies, executable, deps and runtimeconfig files, resources, Templates/CSharp and Templates/CSharp472 manifests, fragments and entry points.
2. Stage the adapter and only required private dependencies. Exclude VS Code JavaScript, Node modules, developer tools, symbols, solution settings, environment files, credentials and host SDK assemblies. Reuse notice provenance and inventory logic where applicable. Include the runtime and all redistributed package notices. Verify new adapter dependencies separately.
3. Mark payload content for VSIX inclusion, preserve paths and generate a file hash inventory. Build with desktop MSBuild. Use separate artifacts/visualstudio and a distinct Visual Studio identity subject to approval. Never install the VS Code archive with VSIXInstaller. Inspect ZIP entries, size, manifest, pkgdef, MEF assets, architecture, runtime, hashes and exclusions before deployment.
4. Resolve backend/ApiEmmet.Server.exe from the installed extension root using the shell installation record or validated installed assembly location. Reject shadow-copy uncertainty, external paths, links, missing inventory entries or mismatched hashes. No solution, PATH, current-directory or shell fallback. The inventory detects corruption. It cannot protect against replacement of the entire installation.
5. F5 to an experimental instance first. Later use VSIXInstaller on a disposable separate 2026 instance outside the repository and test disabled, updated and uninstalled states. Check the [13C gates](visual-studio-testing-strategy.md).

[Microsoft signing guidance](https://learn.microsoft.com/en-us/visualstudio/extensibility/signing-vsix-packages) distinguishes assembly signing and package signatures. Check local installer policy for unsigned development packages. Use approved code signing and timestamping for release, verify the final signed artifact and recheck current Marketplace rules before any submission. Self-issued signatures are unsuitable for Marketplace. Publisher, certificate, license and public distribution remain undecided. No VSIX for Visual Studio was produced.
