# Development setup · 2026-12-27

## Prompt 13B.1 · Windows x64 foundation

Visual Studio Community 2026 18.13.2 now supplies VSSDK and desktop MSBuild. The 17.14 SDK package baseline and Framework 4.7.2 build were verified in that host. See [current inventory](visual-studio-foundation-report.md) and [build commands](../extensions/visualstudio/README.md).

The original 13A assessment follows.

## Observed on this Windows x64 machine

The standard Program Files Visual Studio and Installer locations, vswhere, ProgramData instance registry, uninstall records, LocalAppData profiles and PATH showed no Visual Studio Community, Professional, Enterprise or Build Tools installation. No experimental profile, devenv, standalone MSBuild, VSIXInstaller, VSSDK workload or cached VS SDK packages were detected. A nonstandard isolated installation cannot be excluded.

dotnet --list-sdks reported 10.0.405. dotnet msbuild -version reported 18.9.25.57119. This is the SDK MSBuild engine. The machine-wide .NET Framework reference assemblies directory was absent. Cached Microsoft.NETFramework.ReferenceAssemblies.net472 1.0.3 serves the generator tests. Neither that cache nor the installed Framework runtime supplies an IDE or VSIX targets. No installation or IDE setting was changed.

## Proposed developer environment

1. On an authorized Windows x64 host use Visual Studio 2026 with [Visual Studio extension development](https://learn.microsoft.com/en-us/visualstudio/extensibility/installing-the-visual-studio-sdk?view=vs-2026) (Microsoft.VisualStudio.Workload.VisualStudioExtension), VSSDK, desktop MSBuild, C# tooling and the .NET Framework 4.7.2 targeting pack and SDK. Include .NET desktop development for sample projects. Keep .NET 10 SDK for the backend.
2. Start with classic C# VSIX, net472 adapter and [Microsoft.VisualStudio.SDK 17.14.40265](https://www.nuget.org/packages/Microsoft.VisualStudio.SDK/17.14.40265) plus [Microsoft.VSSDK.BuildTools 17.14.2094](https://www.nuget.org/packages/Microsoft.VSSDK.BuildTools/17.14.2094) as private build tooling. Candidate pins require restore, advisory review and a real build. Use the SDK editor references and framework composition assemblies. Do not ship host assemblies. No modern Extensibility SDK needed. See [compatibility](visual-studio-extensibility-comparison.md).
3. Verify with vswhere.exe -all -products * -requires Microsoft.VisualStudio.Component.VSSDK Microsoft.Component.MSBuild -property installationPath from the Installer directory. Record instance version, edition and installed C# workload. In its Developer PowerShell run msbuild -version and verify the VSIX project template, net472 reference directory and VSIXInstaller.exe under Common7/IDE.

VS Code and a terminal suffice to edit all sources, build the existing solution, launch the server and run headless contracts. Plan to use desktop MSBuild /restore /t:Build on the VSIX project from Developer PowerShell, including on a provisioned Windows runner. CLI-only packaging with BuildTools may work but is unverified here. A full IDE is required for template creation via UI, F5, [experimental instance](https://learn.microsoft.com/en-us/visualstudio/extensibility/internals/createexpinstance-utility?view=visualstudio), actual MEF and IntelliSense, installation and debugging. See [experiment steps](visual-studio-feasibility-report.md).
