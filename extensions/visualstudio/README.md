# API Emmet for Visual Studio · advanced customization

For 13C.3 use the [installer guide](../../docs/visual-studio-installation-guide.md) with the [required suffix configuration refresh](../../docs/release-installation-certification-report.md) after installation, upgrade and removal. Keep historical deployment and installer evidence separate.

[13C.2 host validation](../../docs/release-host-validation-report.md) covers the configuration-switch fix and accessible field names. Rebuild before deploying to the authorized suffix. Repeat [manual checks](../../docs/release-manual-signoff-checklist.md) with physical keys.

See the [release validation matrix](../../docs/release-validation-matrix.md). For 13C.2 use an isolated experimental host, synthetic local specifications and fresh output directories. Keep remote tests on approved isolated loopback. No distribution or primary-instance installation is authorized.

Internal 0.5.0 introduces reviewed pack, HTTPS and output workflows. See [validation evidence](../../docs/visual-studio-advanced-customization-report.md) and [HTTPS and junction test setup](../../docs/visual-studio-testing-strategy.md). Only run consumer checks on disposable synthetic fixtures.

Internal version 0.4.0 adds target detection, explicit security and media choices, upload and download settings, and regeneration from review. See the [generation report](../../docs/visual-studio-intelligent-generation-report.md). The Intelligent consumer check compiles both profiles and runs synthetic local loopbacks.

Internal Windows x64 development package. Use [the user guide](../../docs/visual-studio-user-guide.md) for native suggestions and explicit expansion, and the [completion report](../../docs/visual-studio-completion-report.md) for evidence and limitations. EmmetProbe remains a separate experiment.

Use Visual Studio 2026 with the extension workload, Framework 4.7.2 developer references, desktop MSBuild, .NET SDK with .NET 10 targeting support and Node 22.22+ for staging. Build from the repository root in Developer PowerShell. Restore requires NuGet access or a populated cache. Staging uses a new ignored directory each time. Restage after backend or template changes.

~~~powershell
node extensions/visualstudio/packaging/stage.mjs
msbuild extensions/visualstudio/src/ApiEmmet.VisualStudio/ApiEmmet.VisualStudio.csproj /restore /t:Rebuild /p:DeployExtension=false
dotnet test extensions/visualstudio/tests/ApiEmmet.VisualStudio.Tests
pwsh -File extensions/visualstudio/tests/verify-consumers.ps1
pwsh -File extensions/visualstudio/tests/verify-consumers.ps1 -Completion
pwsh -File extensions/visualstudio/tests/verify-consumers.ps1 -Intelligent
pwsh -File extensions/visualstudio/tests/verify-consumers.ps1 -Advanced
pwsh -File extensions/visualstudio/packaging/verify.ps1
~~~

The verifier copies the checked archive to artifacts/visualstudio/ApiEmmet.VisualStudio-advanced-customization-win-x64.vsix. Keep the VS Code archive separate. The shell project and linked-source adapter tests are outside ApiEmmet.sln. Run them on Windows x64 with fresh test output when runtime inventory changes.

See [isolated deployment and test steps](../../docs/visual-studio-manual-test-checklist.md), [results](../../docs/visual-studio-foundation-report.md), [client details](../../docs/visual-studio-rpc-client.md) and [security policy](../../docs/visual-studio-security-design.md).
