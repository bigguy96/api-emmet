# Generate C# DTOs

The default examples target .NET 10. See [generation profiles](template-packs.md) for .NET Framework 4.7.2 mappings, authentication delegates, serialization and cancellation differences.

API Emmet projects schemas from the loaded specification into .NET 10 C# declarations. Select a component, an endpoint's request or response, or all named components and endpoint payloads. Combined generation produces an `ApiClient` service method and its JSON request and successful response DTOs. DTOs can also be generated separately while you continue using the original service or inline templates.

## CLI

Run these commands from the repository root. The final example writes the service and each DTO into its own file.

~~~powershell
$spec = 'tests/ApiEmmet.UnitTests/Fixtures/SampleApi.openapi.json'
dotnet run --project src/ApiEmmet.Cli -- schema-list --spec $spec
dotnet run --project src/ApiEmmet.Cli -- schema-inspect --spec $spec WeatherForecast
dotnet run --project src/ApiEmmet.Cli -- dto --spec $spec WeatherForecast --namespace MyApp.Models
dotnet run --project src/ApiEmmet.Cli -- dto-dependencies --spec $spec GET GetWeatherForecast --scope Response
dotnet run --project src/ApiEmmet.Cli -- dto-all --spec $spec --output-dir ./Generated
dotnet run --project src/ApiEmmet.Cli -- expand --spec $spec api:GET:GetWeatherForecast --with-dtos --layout MultipleFiles --output-dir ./Generated
~~~

`dto-dependencies` accepts an endpoint abbreviation or a method and exact operation ID or route. `--scope` accepts `All`, `Request`, and `Response`. Use `--output` for one file or `--output-dir` for generated filenames, with `--overwrite` to replace regular files explicitly. The CLI checks all target paths before writing. An operating-system or concurrency failure during a batch can leave earlier files in place.

Schema selection uses exact component names or JSON Pointers. Selecting a schema generates its transitive dependencies once. A primitive, standalone array, or dictionary can produce zero declarations when its elements or values require no DTO. `dto-all` emits supported components and inline endpoint DTOs. It reports unsupported schemas on stderr with exit status 1. API-specific support is always determined from the loaded specification.

Generation limits each result to 1,024 models. Each dependency walk allows up to 64 nesting levels and 16,384 traversals. For a large specification, generate a subset of its schemas or expand one endpoint at a time.

## Abbreviations and VS Code

- `api:weather:dto:WeatherForecast:model` generates the selected model and its dependencies. Percent-encode special characters in the schema name. Completion encodes them automatically.
- `api:weather:GET:GetWeatherForecast:csharp-service:with-dtos` generates a complete C# file with a service method and the required DTOs.

These forms use positions that cannot be mistaken for an existing method or template abbreviation. The shorter operation abbreviations and the original inline template still work. Combined generation uses the bundled service template.

Use **Browse Schemas** or **Inspect Schema** to find a component by name. The DTO commands can preview files or save them into a local directory. A single file can be inserted into the original empty C# editor. To expand a DTO abbreviation in the editor, place it on its own in an otherwise empty C# document.

## Configuration

| Setting | Default | Effect |
| --- | --- | --- |
| `--namespace` | `ApiEmmet.Generated` | Dotted C# namespace for all generated files. In VS Code set `apiEmmet.dtoNamespace`. |
| `--naming` | `PascalCase` | `Preserve` retains existing component casing where it can form a legal identifier. Property names use PascalCase. |
| `--suffix` | Empty | Appends an ASCII alphanumeric suffix to model names. |
| `--collection` | `Array` | Use `List` to emit `List<T>` for OpenAPI arrays. |
| `--layout` | `SingleFile` | `MultipleFiles` emits per-model files and a separate `ApiClient.cs` for combined generation. VS Code prompts for the layout. |
| `--no-xml` | XML comments enabled | Omits documentation comments. |
| `--no-attributes` | Serialization attributes enabled | Omits optional property attributes and extension-data capture. The enum converter remains because changing its encoding would change wire values. |

Use identical generation options when reusing classes between runs. Combined output contains dependencies and is designed to compile together. When generating multiple methods separately into one project, keep a single copy of each model and consolidate service methods or give each output its own namespace.

The server returns source text and filenames for clients to handle. The extension checks Workspace Trust, validates returned filenames, uses a user-selected directory, and asks before replacing files. Generated code requires a caller-provided `HttpClient` and any configured authentication callback. [Type mappings](schema-type-mapping.md) · [Protocol](json-rpc-protocol.md)
