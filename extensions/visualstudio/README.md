# API Emmet for Visual Studio · intelligent generation

Internal version 0.4.0 adds target detection, explicit security and media choices, upload and download settings, and regeneration from review. See the [generation report](../../docs/visual-studio-intelligent-generation-report.md). The Intelligent consumer check compiles both profiles and runs synthetic local loopbacks.

Internal Windows x64 development package. Use [the user guide](../../docs/visual-studio-user-guide.md) for native suggestions and explicit expansion, and the [completion report](../../docs/visual-studio-completion-report.md) for evidence and limitations. EmmetProbe remains a separate experiment.

Use Visual Studio 2026 with the extension workload, Framework 4.7.2 developer references, desktop MSBuild, .NET SDK with .NET 10 targeting support and Node 22.22+ for staging. Build from the repository root in Developer PowerShell. Restore requires NuGet access or a populated cache. Staging uses a new ignored directory each time. Restage after backend or template changes.

~~~powershell
node extensions/visualstudio/packaging/stage.mjs
msbuild extensions/visualstudio/src/ApiEmmet.VisualStudio/ApiEmmet.VisualStudio.csproj /restore /p:DeployExtension=false
dotnet test extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests
pwsh -File extensions/visualstudio/tests/verify-consumers.ps1
pwsh -File extensions/visualstudio/tests/verify-consumers.ps1 -Completion
pwsh -File extensions/visualstudio/tests/verify-consumers.ps1 -Intelligent
pwsh -File extensions/visualstudio/packaging/verify.ps1
~~~

The verifier copies the checked archive to artifacts/visualstudio/ApiEmmet.VisualStudio-intelligent-generation-win-x64.vsix. This is separate from the VS Code artifact. The shell project uses VSSDK and the headless test project links the same backend sources. Neither is included in ApiEmmet.sln. Run tests on Windows x64. For a fresh stage with a changed runtime inventory, clean the test output directory first.

See [isolated deployment and test steps](../../docs/visual-studio-manual-test-checklist.md), [results](../../docs/visual-studio-foundation-report.md), [client details](../../docs/visual-studio-rpc-client.md) and [security policy](../../docs/visual-studio-security-design.md).
