# Windows distribution support

| Component | Declared or required | Checked locally | Limits |
|---|---|---|---|
| Windows | x64 desktop | Windows 11 Pro 10.0.26300 x64, NTFS | Other builds and clean machines untested |
| Visual Studio 0.5.0 | Community [18.0,), amd64, Core Editor [18.0,) | Community 2026 18.13.12514.329, isolated suffix | Minimum, Professional, Enterprise, minimal workloads and primary profiles unverified |
| Code 0.1.0 | Desktop ^1.96.0, win32-x64, workspace extension | 1.151.1 isolated profiles | Minimum, web and remote hosts unverified |
| csharp-net10 | C# 14 and modern project dependencies | Five advanced consumer compilations | Bring SDK and references for compilation |
| csharp-net472 | C# 7.3, Framework 4.7.2 references, System.Net.Http and applicable Newtonsoft.Json | Five advanced consumer compilations | Targeting pack or equivalent reference assemblies for compilation |

ARM64, x86, macOS and Linux are outside these candidates. Existing build targets confer no additional support. No second authorized account, separate drive or other IDE edition was available.

For use, VS relies on the host SDK assemblies and C# editing/project support for project-aware workflows. Code supplies its own extension runtime. C# tooling in Code is optional. Neither package declares external .NET 10 SDK/runtime, npm, standalone Node, Git, desktop MSBuild, VSSDK development workload or Framework targeting packs as backend prerequisites. Both use a self-contained .NET 10.0.16 server. PATH isolation and dependency inspection support this assessment. Development tools remained installed. A VS host may need project tooling for automatic target detection.

For builds see [reproduction](release-build-reproducibility-report.md). For local use see the [VS](visual-studio-installation-guide.md) and [Code](vscode-installation-guide.md) guides and [servicing caveat](release-installation-certification-report.md).
