# Installing API Emmet 0.5.0 for Visual Studio

Internal Windows x64 candidate for Visual Studio 2026 (18.0 or later, Core Editor). Use Community with C# project support for this walkthrough. The extension includes a local self-contained backend. You do not need the extension development workload or Node to run it. Compiling generated C# separately requires your project's SDK or Framework references and dependencies shown in review.

Obtain the approved VSIX and compare Get-FileHash (SHA-256) with the trusted build record. Confirm provenance separately. Close the test IDE. Use a disposable instance only. In Developer PowerShell set $file to the full downloaded path, $instance to the verified Community instance ID from vswhere and $suffix to the approved nonempty experimental suffix.

~~~powershell
if (!$instance -or $suffix -notmatch '^ApiEmmet[A-Za-z0-9]+$') { throw 'Check isolated target' }
& "$env:VSINSTALLDIR\Common7\IDE\VSIXInstaller.exe" "/instanceIds:$instance" "/rootSuffix:$suffix" $file
~~~

1. Check the target before accepting. If the installer lacks suffix support or fails, stop. Never fall back to the primary profile. Launch devenv with /RootSuffix and the same suffix. Check Manage Extensions for API Emmet (development), version 0.5.0.
2. Open a saved local solution. Use Tools → API Emmet → Enable API Emmet for Current Solution. Check the path and Backend Status. Load Specification, pick a trusted local OpenAPI JSON or YAML, enter weather and choose Authorize and load. Avoid remote sources pending policy review.
3. Browse Endpoints. For a GET operation named GetForecast try `api:weather:GET:GetForecast:csharp-inline` in a C# document. Use explicit expansion and review the generated source. Generate Method with DTOs for a typed operation, inspect the target and file plan and use an empty private directory. Existing files block creation. Generated code is never executed automatically.
4. If commands are missing, verify the suffix, host and version. Check Show Output for startup failures. Restore a verified full package if files are missing. Close the solution and IDE before servicing. Use the same installer target for a newer compatible VSIX or replace $file in the command with "/uninstall:ApiEmmet.VisualStudio.2BBC0FAD-3852-45BA-A71F-866D20C17615" for removal. Check commands disappear on restart. Reinstall from a checked copy. Keep your generated files, specifications and packs. Enable again and reauthorize sources and custom packs each session.
