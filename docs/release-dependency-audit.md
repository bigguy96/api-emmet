# Dependency and notice review • 2026-12-29

Checked Windows x64 with SDK 11.0.101 targeting .NET 10, desktop MSBuild 18, Node 22.22.0 and the committed npm lock. Initial sandbox registry access failed. Queries succeeded with ordinary registry access. No change to the lockfile or package sources.

## Reproduction and evidence

1. Restore the solution, Windows tests and classic projects. Use desktop MSBuild /t:Restore /p:DeployExtension=false on the latter. Set VSToolsPath in the audit process to the installed MSBuild/Microsoft/VisualStudio/v18.0 directory. Without that path SDK evaluation failed for both classic projects.
2. Run dotnet package list --project PATH --no-restore --include-transitive --vulnerable --format json, then repeat with --deprecated in place of --vulnerable. PATH covers ApiEmmet.sln, VS adapter, EmmetProbe, VS adapter tests and HttpsFixture separately. Review errors as well as returned frameworks. Local evidence includes rcSolution.json, rcSdkBefore.json, rc-vulnerable-*.json and rc-deprecated-*.json in artifacts.
3. Run npm.cmd --prefix extensions/vscode audit --json. Compare package-lock.json packages with package.json and packaged production dependencies. Local rcNpm.json reported 228 dependencies including tooling and optional platform variants, zero known advisories. All 228 lock entries had license and integrity fields. The deprecated secretlint preset 10.2.2 is a tooling dependency. Coordinate replacement with the packaging tool update. No npm audit fix.
4. Inventory project.assets.json package libraries across all eleven projects, classify direct entries using project.frameworks.dependencies, read each matching local nuspec license or licenseUrl. Local rcPackages.json lists 167 distinct package/version pairs, all with a declaration or link. Counts overlap. No solution-wide NuGet lock was present. Preserve the SDK, RID, assets snapshots and hashes when reproducing a candidate.

| Graph | Resolved package entries | Principal direct inputs |
| --- | ---: | --- |
| Core / CLI / Server | 4 / 4 / 14 | Microsoft.OpenApi and YamlReader 3.11.1, Scriban 7.6.1, project references, StreamJsonRpc 2.26.150 |
| Sample API / modern / Framework | 3 / 0 / 3 | ASP.NET OpenAPI, Swagger UI, Framework reference assemblies and Newtonsoft.Json |
| VS / development probe | 129 / 125 | Visual Studio SDK 17.14.40265 and BuildTools 17.14.2094, MessagePack 2.5.307 override. Adapter also references Roslyn 5.12.0 and Newtonsoft.Json 13.0.4 |
| Shared / adapter / HTTPS tests | 31 / 24 / 14 | xUnit 2.9.3, Test SDK, Roslyn, reference assemblies, linked server with StreamJsonRpc |
| VS Code | See npm lock | vscode-jsonrpc, TypeScript, ESLint, VS Code typings, VSCE, ZIP tooling and their transitives |

## Findings

Two High and ten Moderate advisories applied to the same transitive MessagePack 2.5.192 dependency in each classic graph. See [first High advisory](https://github.com/advisories/GHSA-hv8m-jj95-wg3x) and [second High advisory](https://github.com/advisories/GHSA-vh6j-jc39-fggf). RC-05 pins the existing server version 2.5.307. No remaining NuGet advisory matches in the audited graphs. The VS adapter exchanges JSON over stdio. We found no use of MessagePack deserialization by adapter code. The pin does not service Visual Studio itself. NuGet marks xUnit v2 and related assert, core and extensibility packages legacy. Plan v3 migration separately with Framework compatibility checks.

The staged index covers 15 entries including runtime 10.0.16, its third-party notices, and dependency texts. Examples include Scriban BSD-2-Clause, OpenAPI, SharpYaml and StreamJsonRpc MIT, xUnit Apache-2.0, and separate Microsoft SDK license files. System.Text.Json is supplied by the runtime. Packaging scripts use installed package files and vendored texts where needed. Verify inclusion independently of license compatibility.

Feeds can lag, exclude servicing issues or miss platform-specific dependencies. This review did not audit compiler binaries, every dependency's source or every license term. A declaration is not legal clearance. Before Prompt 14, maintainers must decide the project license, validate redistribution and attribution, verify publisher identity and define signing, key custody and provenance. No license chosen or signing performed.
