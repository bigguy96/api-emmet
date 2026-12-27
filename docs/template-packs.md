# Generation profiles and template packs

[Compilation, runtime and packaging results](template-validation-report.md)

Core, CLI and Server run on .NET 10. Generated clients have no API Emmet runtime dependency. Keep existing abbreviations and use a profile to choose the consumer target.

| Profile | Consumer | Serializer | Dependencies |
| --- | --- | --- | --- |
| `csharp-net10` (default) | net10.0, C# 14 | System.Text.Json | Microsoft.NETCore.App |
| `csharp-net472` | .NET Framework 4.7.2, C# 7.3 | Newtonsoft.Json 13.0.4 | mscorlib, System, System.Core, System.Net.Http, System.Xml |

## Try a custom pack

Run these commands from the repository root with the CLI on PATH, or replace `api-emmet` with `dotnet run --project src/ApiEmmet.Cli --`.

~~~sh
api-emmet profiles list
api-emmet profiles inspect csharp-net472
api-emmet templates list
api-emmet templates scaffold team --profile csharp-net472 --output-dir ./team
api-emmet templates inspect team --pack-dir ./team
api-emmet templates validate --pack-dir ./team
api-emmet templates reload --pack-dir ./team
api-emmet expand api:GET:GetAlertSeverities --spec tests/ApiEmmet.UnitTests/Fixtures/SampleApi.openapi.json --profile csharp-net472 --pack team --pack-dir ./team --with-dtos --namespace Example.Client
~~~

Scaffolding requires a new directory. Keep the manifest alongside the templates when distributing the pack. Replace the display name, description and version. Keep a distinct identifier of 1–64 ASCII letters, digits, underscores or hyphens. The JSON manifest specifies a numeric dotted version, `contextVersion` 1, `profiles`, `modes`, `capabilities` and `dependencies`. Profile IDs declare framework compatibility. Use the [modern manifest](../src/ApiEmmet.Core/Templates/CSharp/manifest.json) and [legacy manifest](../src/ApiEmmet.Core/Templates/CSharp472/manifest.json) as examples. Keep the complete file tree even if you narrow the declared modes. Unsupported operations fail at generation. Dependency lists are informational and never trigger installation.

Core reads the two packaged directories first, followed by the supplied pack roots in order. Each configured directory contains one manifest. There is no recursive search for packs. The CLI accepts multiple roots separated by the OS path separator. Duplicate IDs, including case differences, produce errors and prevent generation with that configuration. Configured packs and loose entries are read afresh on each request. With no custom directories configured, Core reuses parsed installation templates until reload or process restart. Reload clears the bundled cache and runs discovery and validation again. No global registration database is needed. Bare `templates` and `--template-dir` retain loose entry-point selection. Loose templates also use the restricted context and cannot include files.

## Authoring with context version 1

For example, create `helpers/banner.sbn` containing the first line below, then place the second line at the start of `csharp-service.sbn`.

~~~scriban
// Generated for {{ profile.target_framework }} by {{ options.team }}
{{ include 'helpers/banner.sbn' }}
~~~

Pass `--template-options '{"team":"Platform"}'` or set `apiEmmet.templateOptions` to the equivalent object. Values are strings. Use identifier keys. Use `--serializer Newtonsoft.Json` to require a matching serializer. Serializer selection is tied to the profile. Use DTO flags such as `--suffix Dto --collection List --naming PascalCase --no-xml` with combined or DTO generation. Change a method name in the service template with `Fetch{{ model.method_name }}`. Prefer the suffix and naming options for DTOs so that references change consistently.

The supported Scriban subset includes data paths, simple literal comparisons, Boolean operators, `if`, `else if`, `else`, collection `for` loops, captures and simple path assignments. Built-in functions, arbitrary expressions, dynamic includes and general-purpose scripts are unavailable. Use literal `{{ include 'helpers/file.sbn' }}` directives rooted at the pack, forward slashes and simple filename segments. Fragments must parse independently. Core expands them before rendering.

| Scope | Available data |
| --- | --- |
| All templates | `context_version`, `profile` including `id`, `target_framework`, `language_version`, `serializer`, `capabilities`, `type_mappings` and dependencies, `options`, `api.title`, `api.version`, and DTO settings `namespace`, `naming`, `suffix`, `collection` when applicable |
| Selected operation | `endpoint.operation_id`, `method`, `path`, `path_parameters`, `request` media and schema references, `responses` with status codes and media. Schema-only requests have no endpoint. |
| Service, inline, request and transfer templates | `model.method_name`, `http_method`, `method_arguments`, `path_expression`, `query_parameters`, `header_parameters`, `body`, `response`, `authentication`, `transfer_body.fields`, `file_input_name` and `transfer_namespace`. Each field belongs to `model`. Earlier fragments supply header, credential, transfer and request code to the following stages. |
| Request/credentials | `model.provider_name`, `credentials` with scheme literals, kind, name and scope expressions, plus authentication flags |
| Dto/class and Dto/enum | `model.name`, `documentation`, `attributes`, `properties` with name, type, wire_literal, required, nullable, ignore_null and extension_data, or `members` with name and value and the `numeric` flag |
| Dto/client and Dto/document | `model.code` and client flags `uses_json`, `uses_provider` or document `namespace` |

Use the C# literal fields for wire names. Ordinary description, path and option strings are data and may be unsafe to interpolate directly into source. Validate the resulting application code. Template validation checks metadata, files, includes and syntax. It cannot establish member availability on every execution path, C# compilation, runtime correctness or safe behavior of generated source.

## Configuration and trust

Explicit generation requests take precedence. For combined generation a method selection takes precedence over the DTO selection. VS Code uses workspace settings over user defaults, then optional project detection, then the modern default. The selected profile supplies its default pack unless a pack is explicitly configured. User and workspace directory lists are combined after authorization. See [VS Code settings](vscode-extension.md). Clear an explicit profile or pack to return to automatic selection.

Project detection reads literal target and language properties from up to 32 candidate project files in the active workspace folder. It considers ancestors and literal relative links, including classic projects with XML namespaces. Multiple targets, conflicting profiles, conditional or unresolved metadata and ambiguous language versions require developer selection. Imports, glob membership, exclusions and custom targets are not evaluated. Override the suggestion when the workspace uses these features. No project is modified.

Restricted Mode keeps the backend stopped. Trusted workspaces require separate session approval for workspace pack paths. RPC callers must authorize paths before forwarding them. Templates receive copies of primitive data, lists and maps. There are no host delegates, reflection helpers, credentials, environment, network or general file loader. Never put secrets in option values or specifications. Source files are limited to 64 KiB each, with 64 templates and a 512 Ki-character expansion budget per pack, 12 include levels, 32 nested blocks, 4,096 loop iterations, 2 Mi characters per render and 16 Mi across generation stages. Cancellation is cooperative with a two-second render deadline and a 15-second check between renders.

The renderer runs in process. Timeouts do not isolate memory, concurrent filesystem changes or a compromised host. Use stable local directories and review changes before generating. Do not run unfamiliar generated code. The server returns text only.

## Legacy differences

- DTO properties use setters and preserve nullable value types. Required non-null properties use Json.NET Required.Always. Required nullable properties use AllowNull. Optional non-null properties use DisallowNull and omit null on write. Optional nullable properties allow explicit null and serialize absent values as null after deserialization. A plain property cannot distinguish absent and explicit null in memory. Reference nullability has no C# 7.3 compiler enforcement. Legacy DTOs require serialization attributes.
- Original JSON names are retained. Custom enum converters enforce declared string and integer values. Json.NET defaults differ in case matching and coercion. Date-only and time-only values use strings to retain wire spelling, date-times use DateTimeOffset, durations use TimeSpan and untyped JSON uses JToken. Supply correctly formatted strings for date and time parameters. Modern DTOs retain DateOnly, TimeOnly, JsonElement, required members, nullable annotations and System.Text.Json attributes.
- Authentication callbacks and credential providers return Task on legacy and ValueTask on modern. Combined provider clients expose ApiClient.ICredentialProvider. Pass the implementation's GetCredentialAsync method group. Keep secrets in application code or a credential store at runtime.
- Legacy HTTP sends and destination stream copies accept cancellation tokens. ReadAsStringAsync, ReadAsStreamAsync and LoadIntoBufferAsync have no token overload here. Cancellation may wait for a read to finish. JSON is buffered and Json.NET conversion runs synchronously in memory. File transport remains asynchronous. Dispose owned downloads and respect stream ownership. Legacy HTTP exceptions lack modern status-code constructors.

## Run the consumers

Start `dotnet run --project samples/SampleApi --no-launch-profile -- --urls http://127.0.0.1:51839`. Run `dotnet run --project samples/SampleConsumer` and, on Windows with a compatible .NET Framework runtime, `dotnet run --project samples/LegacyConsumer`. Both use the same synthetic multipart upload, metadata DTO and authenticated GET with a custom header. The checked-in clients were generated from the Development environment's `/openapi/transfers.json`, using `--api-name api --with-dtos`, the matching profile and namespaces `Sample.UploadMetadata` and `Sample.DownloadSecure`.

Roslyn tests use C# 7.3, Microsoft's 4.7.2 reference assemblies and the net45 Newtonsoft.Json assembly. These compile checks are separate from running the Windows samples. The samples exercise a subset of operations and use only local synthetic data.
