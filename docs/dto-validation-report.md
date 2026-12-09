# Automatic C# DTO validation

Validation ran on Windows x64 against the .NET 10 solution and VS Code extension. The original method-only tests were retained. A separate regression compiles a complete service file with automatically generated DTOs for each of the 27 operations in the OpenAPI document served by live SampleApi. Each operation uses its own test namespace, and the compilation supplies no SampleApi model types.

## Build and test results

| Check | Result |
| --- | --- |
| `dotnet build ApiEmmet.sln` | Passed with zero warnings and zero errors. |
| `dotnet test ApiEmmet.sln --no-build --no-restore` | 131 passed, zero failed or skipped. The preexisting 117-test suite also passed before the DTO regression tests were added. |
| TypeScript and ESLint | Passed with the extension's locked dependencies. |
| `npm --prefix extensions/vscode test` | 21 passed and zero failed. The optional public HTTPS test was skipped because no test URL was supplied. |
| Windows x64 packaging | Passed. Both locked npm installs reported zero vulnerabilities, and the archive verifier confirmed the four DTO templates and the bundled backend. |

The local package is `artifacts/vsix/api-emmet-0.1.0-win32-x64.vsix` (39,589,580 bytes). SHA-256 is `30b4d566c98566afe7d8249711a53cea2b3309973d271460d1f4a1b8d474fb55`.

## Coverage

| Scenario | Evidence |
| --- | --- |
| Live SampleApi | Retrieves the generated OpenAPI document over localhost and checks its operation inventory. Existing checks still compile both method-only templates and exercise subscription requests. The DTO check compiles the 27 additional combined outputs in Roslyn. |
| Archive Tree, Municipal Ledger, Tile Imaging, Policy Rules, and Courier Dispatch | Compiles representative combined outputs from the independent compatibility fixtures. The inputs cover OpenAPI 3.1, OpenAPI 3.0, Swagger 2.0, YAML, JSON, recursive objects, composed schemas, and authentication metadata. |
| Synthetic Cargo Catalog | Compiles classes and enums together, round-trips nested objects, arrays, typed dictionaries, string and integer enum values, and base64 fields. Executes the generated method through an in-process HTTP handler and verifies exact case-sensitive wire names. |
| Presence and nullability | Tests OpenAPI 3.0 `nullable`, OpenAPI 3.1 type unions, required properties, supported reference narrowing, and unsupported constraint-bearing reference siblings. |
| Naming and graph safety | Reverses component ordering, verifies stable outputs and model reuse, and checks normalized property collisions, reserved filenames, recursion, unsupported polymorphism, and invalid options. |
| CLI and RPC | Exercises discovery, inspection, scoped and combined generation, output files and explicit overwrites, partial generation, aliased catalogs, capability negotiation, and no server writes. |
| VS Code | Checks schema completion against live SampleApi, generated DTO output, bundled templates, and file conflict handling. Native editor and installation evidence is recorded below. |

The final suite includes a regression for aliases such as `GET`. A partial schema abbreviation under that alias can also resemble a method-only abbreviation. The completion provider keeps both interpretations available, and the full grammar resolves them separately.

## Native editor and installation

- The trusted VS Code Development Host passed schema and combined abbreviation completion, DTO insertion, and undo in a real C# editor.
- An isolated Windows x64 VSIX install passed schema completion, recursive DTO and combined generation, schema inspection through the native picker, and a generated-code preview. It loaded live SampleApi JSON and Archive Tree YAML under separate aliases with `dotnet` absent from PATH. A separate installed-backend request verified that bulk generation discovers inline DTOs in a specification with no named components.
- Restricted Mode blocked DTO generation and left the backend stopped. The isolated uninstall and backend process cleanup passed.
- The native folder picker and overwrite confirmation dialog were outside the automated editor run. The TypeScript tests cover filename validation, conflict detection, confirmation decisions, changed files, and file writes.

## Remaining limitations

- DTOs cover JSON serialization shape. Full JSON Schema validation and classes for complex polymorphism remain outside this feature. Directly recursive container types and incompatible `allOf` branches produce diagnostics.
- The current C# HTTP method templates still report unsupported transport and parameter scenarios such as binary or multipart requests and unsupported header serialization. DTO-only projection can still be useful for a supported body shape when the service method is unsupported.
- A combined expansion generates one bundled service method at a time. Use the same options to retain model names across runs. In VS Code a complete generated file can be inserted into an empty C# editor. Multiple-file output is available through the output directory workflow.
- Optional C# properties cannot distinguish a missing value from an explicit JSON null. Release packaging and installation verification in this phase target Windows x64.
