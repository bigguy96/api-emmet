# Development host compatibility · 13C.2

## Environment

Windows 11 Pro x64, 11th Gen Intel Core i5-1135G7 at 2.40 GHz, eight logical processors and approximately 16 GB RAM. Visual Studio Community 2026 18.13.2, executable build 18.13.12514.329, desktop MSBuild 18.13.2-1.26607.2, suffix ApiEmmet13B. Installed workloads include Core Editor, Web, Managed Desktop and Visual Studio Extension development. VSSDK component 18.13.12501.278, SDK package 17.14.40265, BuildTools 17.14.2094. Framework reference directories include 4.0, 4.5–4.5.2, 4.6–4.6.2, 4.7.1, 4.7.2 and 4.8.

.NET SDKs 10.0.405 and 11.0.101. Microsoft.NETCore.App, Microsoft.AspNetCore.App and Microsoft.WindowsDesktop.App each at 10.0.16 and 11.0.1. Node 22.22.0, npm 10.9.4, PowerShell 7.7.1 and VS Code 1.151.1 x64. The Visual Studio 0.5.0 adapter targets net472 and uses the packaged local .NET 10 backend. VS Code 0.1.0 used separate user-data and extension directories. [Artifact identity](release-host-validation-report.md) controls applicability.

## Project decisions

A disposable seven-project solution held the first seven projects below. Separate Gate, Switch and consumer projects supplied editor, lifecycle and compilation controls. No user solution was opened for testing.

| Document context | Live Configure observation |
|---|---|
| SDK net10.0 Gate | csharp-net10, C# 14, System.Text.Json |
| SDK net472 Legacy | csharp-net472, C# 7.3, Newtonsoft.Json |
| Traditional v4.7.2 Classic | Same legacy selection and successful Both preview |
| Multi net10.0 and net472 | Required selection. Explicit net472 preview worked. |
| Unsupported net11.0 | Required a choice despite installed SDK |
| Same, second net10.0 project | Detected modern on owned source. Linked external source required selection. |
| Exclude, third net10.0 project | Detected modern on owned file. Generated directory excluded from Compile. |
| External C# opened outside projects | Miscellaneous Files, unresolved or unsaved, required choice |
| Untitled C# buffer | Editor probe inserted and undid text without saving. Profile picker unverified here. |
| Shared project imported by P1 and P2 | Detected all three owners, required an explicit choice, displayed net472 references and a compatibility warning after override. Switching to P1 invalidated reviewed output. |
| P2 unloaded through Solution Explorer | Reopening shared source listed P1 and shared only. Opening P2 source required a manual choice with unresolved context. |
| 50 loaded classic projects | P1 displayed unresolved context and required a choice. Manual net472 opened a preview. The Both method has no JSON body, so a search for Newtonsoft in the source was negative. |

A manual net472 session choice appeared on a net10.0 source. An explicit net10 request took precedence in preview. Reset to automatic. Switching projects did not transfer a previous automatic choice. Debug → Release invalidated reviewed output and insertion after [HV-02](release-host-defect-register.md).

ProjectReader uses IVsSolution, IVsProject, IVsBuildPropertyStorage, editor document services and the active solution configuration. It reads loaded hierarchies with a bounded scan. Ambiguity falls back to explicit choice. No generation-time MSBuild invocation, project import evaluation or package installation. Missing, compound and expression-valued target strings have adapter coverage. Actual missing metadata and project-specific configuration remapping remain unverified.

## Inclusion and compilation

1. Reviewed modern and legacy outputs were created outside projects. All seven original project hashes were unchanged. The extension did not add references or edit project XML.
2. The tester placed copies in disposable Generated directories. DTE found the default-included file and missed the excluded and classic copies. Separate desktop MSBuild Compile item queries confirmed both modern files in Same and neither in Exclude or Classic. A separate custom project listed the linked Widget under Compile and ApiClient under None.
3. Two fresh consumers compiled the reviewed pairs. SDK net10.0 used default inclusion. A traditional v4.7.2 project explicitly listed both files and referenced System.Net.Http and cached Newtonsoft.Json 13.0.4. This models manual inclusion. The Add Existing Item dialog itself was not operated. These builds provided compilation evidence only.

For real projects, inspect Solution Explorer and Build Action, particularly after exclusions or out-of-tree output. Use Add Existing Item only after review. The [matrix](release-host-validation-matrix.md) separates these observations from runtime loopbacks.
