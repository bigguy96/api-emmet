# Feasibility report · 2026-12-27

## Prompt 13B.1 · Windows x64 foundation

The [foundation report](visual-studio-foundation-report.md) records actual experimental package loading, C# broker and buffer behavior, local handshake, process isolation and remaining manual checks. The unavailable-host statements below describe the earlier machine state.

The original 13A assessment follows.

## Conducted on Windows x64

| Objective | Experiment | Observation and implication |
| --- | --- | --- |
| v1 interoperability | Replay the [shared Courier sequence](../tests/ApiEmmet.UnitTests/Fixtures/protocol-v1.json) with the .NET wire harness and actual TypeScript Backend | Initialization, multibyte ID, catalog, endpoint, schema, generation, error and shutdown assertions passed. Controlled stub checked cancellation separately. Existing framing can serve another client. |
| Independent deployment | Verified SHA-256 against [12E](packaging.md), extracted the existing VS Code archive in a unique temporary directory, used its absolute backend executable from an unrelated Unicode working directory with only System32 on PATH | Two local-only children initialized over separate redirected pipes using string ID hé. No listener or machine dotnet command needed. No Visual Studio package was installed. |
| State isolation | Copy Fixtures/Compatibility/courier.json to the temporary working directory. Load under test in child A and list APIs in child B | A reported two endpoints. B returned an empty catalog. Both children used numeric ID 2 independently. Supports private ownership. |
| Pack resolution | Request schema/generate for CargoAddress under each built-in selection in A | Generated source contained System.Text.Json and Newtonsoft.Json respectively. Output was inspected, not executed. Prior target compilation evidence remains in the [framework report](framework-validation-report.md). |
| Clean termination | Send shutdown to A and close B's stdin without shutdown | Both returned 0 with empty stderr. This does not prove forced IDE termination, job containment or pipe cleanup under inherited handles. Temporary files removed. |

The temporary probe used Node standard child processes and compact Content-Length frames. To repeat, use the verified archive and sequence above, drain stderr separately, enforce a 30 s watchdog and delete only the isolated extraction directory after both processes exit. The repeatable repository tests exercise the same wire behavior with the Debug DLL. See [test results](visual-studio-testing-strategy.md).

## Host experiments pending

The [environment inventory](visual-studio-development-setup.md) found no IDE or extension development workload. No Visual Studio build, extension installation, debugger run, shell trust event or editor interaction was possible. Run the following in a disposable Windows account after authorized setup. Keep the probe outside the solution.

1. In 2026 create a classic VSIX Project named EmmetProbe with a custom command item, AsyncPackage and the proposed [manifest](visual-studio-packaging-design.md). Select net472. Use Developer PowerShell in its directory to run msbuild EmmetProbe.csproj /restore /t:Rebuild /p:Configuration=Debug /p:DeployExtension=false. Record actual SDK pins, restore warnings, .vsix entries and target.
2. Set debug startup to the selected instance's Common7/IDE/devenv.exe with /RootSuffix Exp /Log and deployment to Exp only. F5. Confirm the command appears once, loads lazily and writes a fixed marker to Output. Verify pkgdef and MEF composition using the experimental ActivityLog. Never reset an existing user hive.
3. Add an isolated MEF source for editable C# views with one synthetic item when typing api:demo. In a scratch class try Ctrl+Space, colon, Tab, Enter, Escape, regular C# completion and snippets. Trace callback thread and commit ownership without recording text. Abort custom commit if the span conflicts.
4. Add an explicit command replacing only api:demo with a comment using the [edit sequence](visual-studio-editor-integration.md). Introduce a controlled 500 ms delay. Check one Undo, unsaved buffers, moving the caret, closing and switching views, changing text and cancellation. No stale edit is permissible.
5. Bundle a private backend in the probe and repeat the local replay. Deny trust before launch. Verify reload and close with multiple solutions and two IDE instances. Force-stop only the disposable test host and check child PID cleanup. If job assignment fails, prevent activation.
6. Build Release, inspect the archive and later use a disposable separate IDE instance for install and uninstall only with authorization. Record actual edition and build, logs and observed pass/fail per interaction. Preserve command-only fallback if native completion fails.
