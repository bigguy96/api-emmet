# API Emmet implementation plan

13C.3 allows restricted Prompt 14 preparation. Keep the feature freeze through [distribution closeout](release-distribution-report.md), clean-machine and manual validation, policy review, redistribution approval and signing.

[13C.2 host evidence](release-host-validation-report.md) now covers the experimental IDE and isolated VS Code hosts. Keep the freeze through 13C.3 and apply the documented restrictions.

Retain the [13C.1 regression baseline](release-validation-report.md). Require separate licensing, identity, signing and network decisions before distribution.

## Prompt 13A · 2026-12-27

Follow the [architecture](visual-studio-architecture.md), [13B milestones](visual-studio-implementation-plan.md) and [13C gates](visual-studio-testing-strategy.md). Keep Visual Studio tooling separate from the existing cross-platform solution build.

## Stabilization checkpoint · 2026-12-27

The original assessment below is historical. The solution now contains seven projects, including the stdio server and a net472 consumer. The DTO, authentication, transfer and template work is covered in the [current validation](comprehensive-validation-report.md). The next decision concerns a second host. Follow the [readiness assessment](visual-studio-readiness-assessment.md) before writing adapter code. Preserve protocol v1 and the existing Core boundary.

## Assessment basis

Reviewed the five projects in [ApiEmmet.sln](../ApiEmmet.sln), their project files and restored NuGet graph, all four [SampleApi controllers](../samples/SampleApi/Controllers), the request and response models, and [the sample HTTP requests](../samples/SampleApi/SampleApi.http). Compared the controller routes and annotations with the running sample's `/openapi/v1.json` document, which reports OpenAPI 3.1.1. The document contains 25 unique paths and 27 operations. The collection path supports GET and POST, and the subscription item path supports GET and DELETE. The OpenAPI and Swagger UI routes are development tooling and sit outside the operation inventory.

The initial inventory is preserved here as a baseline. The repository now has [development instructions](../AGENTS.md), and the [validation report](validation-report.md) records the V-01 through V-05 remediation and live SampleApi verification.

## Solution and dependencies

All six projects target .NET 10 and enable nullable reference types and implicit usings.

| Project | Current responsibility | Project references | NuGet dependencies |
| --- | --- | --- | --- |
| [ApiEmmet.Core](../src/ApiEmmet.Core/ApiEmmet.Core.csproj) | IDE-independent OpenAPI parsing, abbreviation resolution, and C# template generation. | None | Direct `Microsoft.OpenApi` and `Microsoft.OpenApi.YamlReader` 3.11.1 and `Scriban` 7.6.1. |
| [ApiEmmet.Cli](../src/ApiEmmet.Cli/ApiEmmet.Cli.csproj) | Human-oriented commands for specification inspection and code generation. | `ApiEmmet.Core` | Core packages transitively. |
| [ApiEmmet.Server](../src/ApiEmmet.Server/ApiEmmet.Server.csproj) | Versioned stdio JSON-RPC, session catalog, endpoint metadata, and abbreviation operations for future clients. | `ApiEmmet.Core` | Direct `StreamJsonRpc` 2.26.150 and Core packages transitively. |
| [SampleApi](../samples/SampleApi/SampleApi.csproj) | ASP.NET Core controller API with deterministic seed data, time-dependent forecasts and alerts, and an in-memory subscription store. Development exposes OpenAPI JSON and Swagger UI. | None | Direct `Microsoft.AspNetCore.OpenApi` 10.0.15 and `Swashbuckle.AspNetCore.SwaggerUI` 11.0.1. Transitive `Microsoft.OpenApi` 2.13.0. |
| [SampleConsumer](../samples/SampleConsumer/SampleConsumer.csproj) | Standalone console app for demonstrating generated C# in a real caller. Currently prints “Hello, World!”. | None | None. |
| [ApiEmmet.UnitTests](../tests/ApiEmmet.UnitTests/ApiEmmet.UnitTests.csproj) | Core, CLI, and server tests, Roslyn compilation, and an isolated live SampleApi contract test. | `ApiEmmet.Core`, `ApiEmmet.Cli`, `ApiEmmet.Server`. SampleApi is built as a child-process fixture. | Direct `Microsoft.NET.Test.Sdk` 17.14.1, `Microsoft.CodeAnalysis.CSharp` 5.12.0, `xunit` 2.9.3, `xunit.runner.visualstudio` 3.1.4, and `coverlet.collector` 6.0.4. |

The [VS Code extension](../extensions/vscode/package.json) is a separate TypeScript project. It uses the official VS Code API and `vscode-jsonrpc` to call the shared server. Its npm lockfile pins dependencies independently of the .NET solution.

## SampleApi operation inventory

Every operation has an `operationId`. Paths below use the spelling emitted by OpenAPI. Path parameters are always required. Response codes and schema names come from the generated document. Most schema-bearing responses list `application/json`, `text/json`, and `text/plain` under MVC's response metadata. The three operations with bodies list `application/json`, `text/json`, and `application/*+json`. JSON is the first media type to support in request generation.

| Method and path | Operation ID | OpenAPI coverage |
| --- | --- | --- |
| `GET /WeatherForecast` | `GetWeatherForecast` | 200 array of `WeatherForecast` with a date, temperatures, and a nullable summary. |
| `GET /api/locations` | `GetLocations` | Optional string query `q`. 200 `Location[]` with nested `Country`. |
| `GET /api/locations/{id}` | `GetLocation` | String path `id`. 200 `Location`, 404 `ProblemDetails`. |
| `GET /api/locations/countries` | `GetLocationCountries` | Static route adjacent to `{id}`. 200 `Country[]`. |
| `GET /api/locations/countries/{countryCode}` | `GetLocationsByCountry` | Nested route with string path `countryCode`. 200 `Location[]`, 404 `ProblemDetails`. |
| `GET /api/locations/nearby` | `GetNearbyLocations` | Required double queries `latitude` (−90 to 90) and `longitude` (−180 to 180). Optional `radiusKm` (1 to 20,100, default 500). The 3.1 schema allows numbers or strings. 200 `NearbyLocation[]`, 400 `ValidationProblemDetails`. |
| `GET /api/locations/{id}/conditions` | `GetLocationConditions` | String path `id`. 200 `LocationConditions`, 404 `ProblemDetails`. |
| `GET /api/locations/{id}/forecast/daily` | `GetLocationDailyForecast` | String path `id`. 200 `LocationForecastDay[]` with `date` format, 404 `ProblemDetails`. |
| `GET /api/locations/{id}/forecast/hourly` | `GetLocationHourlyForecast` | String path `id`. 200 `LocationForecastHour[]` with `date-time` format, 404 `ProblemDetails`. |
| `GET /api/locations/{id}/forecast/summary` | `GetLocationForecastSummary` | String path `id`. 200 `LocationForecastSummary` with start and end dates, 404 `ProblemDetails`. |
| `GET /api/alerts` | `GetAlerts` | Optional string `locationId` and optional string-enum `severity` queries. 200 `Alert[]`, 400 `ValidationProblemDetails`. |
| `GET /api/alerts/{id}` | `GetAlertById` | String path `id`. 200 `Alert` with enum severity and timestamps, 404 `ProblemDetails`. |
| `GET /api/alerts/active` | `GetActiveAlerts` | 200 `Alert[]`. Reuses the alert schema. |
| `GET /api/alerts/history` | `GetAlertHistory` | 200 `Alert[]`. Shares its response shape with the active alerts operation. |
| `GET /api/alerts/severities` | `GetAlertSeverities` | 200 array of string-enum values `Advisory`, `Watch`, and `Warning`. |
| `GET /api/alerts/summary` | `GetAlertSummary` | 200 `AlertSummary` with nested severity-count records. |
| `GET /api/alerts/{id}/advice` | `GetAlertAdvice` | String path `id`. 200 `AlertAdvice` with a string array, 404 `ProblemDetails`. |
| `GET /api/alerts/{id}/timeline` | `GetAlertTimeline` | String path `id`. 200 `AlertTimeline` with timestamped items, 404 `ProblemDetails`. |
| `GET /api/subscriptions` | `ListSubscriptions` | 200 `WeatherSubscription[]` with nested boolean preferences. Shares its path with POST. |
| `GET /api/subscriptions/{id}` | `GetSubscription` | `int32` path `id`, from the controller's `{id:int}` route. 200 `WeatherSubscription`, 404 `ProblemDetails`. Shares its path with DELETE. |
| `GET /api/subscriptions/summary` | `GetSubscriptionSummary` | Static route adjacent to `{id}`. 200 `SubscriptionSummary` with integer counts. |
| `POST /api/subscriptions` | `CreateSubscription` | `CreateSubscriptionRequest` with required `name` (maximum 80 characters) and `locationId`. 201 `WeatherSubscription`, 400 `ValidationProblemDetails`. |
| `PUT /api/subscriptions/{id}/location` | `ChangeSubscriptionLocation` | `int32` path `id` and `ChangeSubscriptionLocationRequest` with required `locationId`. 200 `WeatherSubscription`, 400 `ValidationProblemDetails`, 404 `ProblemDetails`. |
| `PATCH /api/subscriptions/{id}/preferences` | `UpdateSubscriptionPreferences` | `int32` path `id` and `UpdateSubscriptionPreferencesRequest` with two nullable booleans. The schema lists both properties as required. 200 `WeatherSubscription`, 400 `ValidationProblemDetails`, 404 `ProblemDetails`. |
| `POST /api/subscriptions/{id}/pause` | `PauseSubscription` | `int32` path `id`. Bodyless POST. 200 `WeatherSubscription`, 404 `ProblemDetails`. |
| `POST /api/subscriptions/{id}/resume` | `ResumeSubscription` | `int32` path `id`. A second bodyless POST with the same response types. |
| `DELETE /api/subscriptions/{id}` | `DeleteSubscription` | `int32` path `id`. Bodyless 204 success, 404 `ProblemDetails`. |

Three contract details affect generation and integration tests:

- Creation uses `CreatedAtAction` and returns a runtime `Location` header. The 201 response in the document declares no headers. Header generation must follow declared metadata.
- The PATCH controller accepts either preference by itself and rejects a request where both values are null or omitted. The emitted schema marks both nullable properties as required. Track property presence and nullability separately, and record this sample contract mismatch as a fixture issue.
- Some numeric response fields allow an integer or number encoded as a string in OpenAPI 3.1. Preserve those representations in normalization and test the C# mapping explicitly. Assert stable contract facts and response shapes during integration tests because forecast values and alert status are time-dependent.

## Missing endpoint and document scenarios

| Priority | Scenario | Proposed coverage |
| --- | --- | --- |
| Initial | Required and optional header parameters, plus declared response headers | A fixture with a correlation or conditional-request header. Document and test `Location` on creation in a later SampleApi change if useful. |
| Initial | Authentication declarations and overrides | Fixtures for bearer and API keys in a header or query, operation-level override of document security, and anonymous operations. Assert credential placeholders and validate that generated text contains no secrets. Add OAuth scope metadata and alternative versus combined schemes after the first pass. |
| Initial | Parameter and endpoint selection edge cases | Repeated and exploded query arrays, two path parameters on one route, path-level parameters with operation overrides, absent or duplicate operation IDs, and ambiguity across methods and similarly named operations. |
| Initial | Additional request and response shapes | Optional body, primitive response, dictionary, multiple success responses, `default` or patterned responses, and nullable versus optional properties. Add focused cases for `application/problem+json` and an empty response. |
| Initial | Source formats and reference diagnostics | Equivalent local JSON and YAML, a remote spec served by the integration harness, OpenAPI 3.0 and 3.1 differences, malformed documents, unresolved references, and unsupported versions. Cover external references explicitly under the loading policy. |
| Later | Non-JSON HTTP payloads and less common methods | Multipart upload, form URL encoding, binary download, true plain text, alternate response media, and HEAD or OPTIONS. MVC's advertised `text/plain` on typed responses alone does not establish a plain-text fixture. |
| Later | Advanced schema and API structure | `oneOf`, `anyOf`, `allOf`, discriminators, recursive models, server variables and overrides, cookie parameters, pagination conventions, callbacks, and webhooks. Prioritize based on real client-generation requirements. |

Prefer small authored specs for independent parser and generator cases. Add SampleApi routes only where exercising actual HTTP behavior adds coverage unavailable from the existing 27 operations.

## Required components

| Component | Responsibility |
| --- | --- |
| Specification source loader | Accept a local path or HTTP(S) URL. Load asynchronously, propagate cancellation, and preserve source identity for diagnostics and relative references. Keep filesystem and HTTP access injectable at the I/O boundary. |
| OpenAPI parser and normalizer | Read JSON and YAML with OpenAPI.NET, collect diagnostics, and project supported documents into an engine-owned operation model. Preserve method, path, parameters and serialization hints, body media types, responses, schemas, and security requirements. Keep OpenAPI.NET types within this boundary. |
| Abbreviation parser | Convert an abbreviation to a typed operation selector and optional template selection. Start with a small, documented grammar. Report invalid tokens and missing selectors with actionable diagnostics. |
| Endpoint index and resolver | Select an exact operation ID or method plus route and report unknown or ambiguous matches. Apply path-level parameter inheritance and operation overrides. Keep abbreviation parsing independent of lookup. |
| Generation model and C# projection | Map normalized metadata into names, types, parameter serialization, request and response handling, and credential placeholders. Define how snippets handle dependency types and `HttpClient` base addresses. Use deterministic ordering and culture-invariant formatting. |
| Template loading and rendering | Load external Scriban files from an explicit template location. Provide a versioned template model and bundled default C# templates. Report template failures with file and location details. Keep language-specific projection and templates behind the generation boundary. |
| Generation orchestration and consumers | Compose parsing, lookup, projection, and rendering into a generation entry point. Keep CLI arguments, output, exit codes, and dependency wiring in the CLI. Use SampleConsumer to demonstrate generated code. Future VS Code and Visual Studio extensions can call the same engine through an adapter. |
| Validation and integration harness | Compile generated C# with Roslyn using explicit .NET 10 reference assemblies and a defined snippet wrapper. Use xUnit for component and negative tests. Run end-to-end generation against the SampleApi OpenAPI document and verify representative generated requests against the sample. |

## Proposed implementation order

Implement one phase at a time. Each phase adds unit tests for the components it introduces and ends with `dotnet build ApiEmmet.sln` and `dotnet test ApiEmmet.sln`. Keep application changes within the projects needed for that phase.

| Phase | Deliverable and acceptance check |
| --- | --- |
| 1. Specification ingestion | Implement asynchronous local JSON and YAML loading and the initial normalized operation model. Cover supported version selection, malformed inputs, cancellation, and local references. Confirm the sample document yields 27 operations. |
| 2. Operation selection | Implement abbreviation grammar and exact operation ID or method-plus-path lookup. Test shared paths, static versus parameterized paths, invalid abbreviations, missing and duplicate IDs, and deterministic ambiguity diagnostics. |
| 3. First generated C# request | Bundle an external Scriban template and generate one JSON GET using `HttpClient`, path and scalar query parameters, and a typed response. Compile representative output with Roslyn and exercise generation through the CLI. |
| 4. Additional HTTP contracts | Add JSON bodies, the remaining sample methods, headers, multiple statuses, validation errors, and 204 handling. Validate compilation for every sample operation supported by the generator and test representative successes and failures against SampleApi. |
| 5. Remote loading and authentication metadata | Add HTTP(S) spec input with cancellation, limits, redirect policy, and safe diagnostics. Generate bearer and API-key placeholders and consume security overrides. Verify remote loading with a local sample host and auth handling with authored specs. |
| 6. Template customization and release readiness | Support selecting and overriding external templates, demonstrate the generated code in SampleConsumer, and document supported inputs and diagnostics. Use custom-template compilation and end-to-end CLI tests as release checks. Revisit advanced formats and IDE integrations after the CLI workflow is stable. |
| 7. Shared server | Implement versioned JSON-RPC over stdio, a bounded in-memory API catalog, and endpoint and abbreviation methods. Verify framing, cancellation, reload, remote loading policy, and graceful shutdown. [Protocol](json-rpc-protocol.md) · [Architecture](server-architecture.md) |
| 8. VS Code extension | The client implements trusted-workspace specification management, endpoint browsing, C# completions, and preview and expansion over stdio. Live testing covers all 27 SampleApi operations. The integration report records the editor checks, stabilized behavior, and VSIX entry criteria. [VS Code extension guide](vscode-extension.md) · [Integration validation](vscode-validation-report.md) |
| 9. Automatic C# DTOs | Resolve dependency graphs and render DTOs with Core's shared C# projection. Expose schemas and combined service generation through the CLI, existing stdio protocol, and VS Code. Validate compiled output, JSON round-trips, and local VSIX installation. [DTO guide](dto-generation.md) · [DTO validation](dto-validation-report.md) |
| 10. Header and authentication generation | Project safe simple-style headers and effective security in Core. Support asynchronous application credentials, explicit alternatives, and transport policy, with CLI, RPC, and editor options. Validate generated requests with mocked handlers and the installed VSIX. [Authentication guide](authentication.md) · [Validation](authentication-validation-report.md) |
| 11. File transfers | Resolve media types in Core, stream binary bodies and downloads, and integrate multipart, forms and text with JSON DTOs, authentication, and headers. Validate with mocked HTTP, live SHA-256 checks and a packaged VS Code client. [Media types](media-type-support.md) · [Validation](file-transfer-validation-report.md) |
| 12. Visual Studio extension | Build a Visual Studio client against protocol v1 after validating the IDE-specific trust, installation, and insertion workflows. |

## Architectural risks

| Risk | Proposed mitigation |
| --- | --- |
| OpenAPI.NET major-version coupling | Core consumes 3.11.1 and SampleApi's ASP.NET Core package uses the 2.x line. Share the serialized contract across a hosted boundary. Prefer a separate SampleApi process for integration or verify the assembly graph before choosing an in-process host that also loads Core. |
| Schema fidelity and generated C# compatibility | Distinguish missing values from explicit null, retain wire names and schema format, and handle type unions deliberately. For unsupported schema shapes, return a targeted diagnostic instead of emitting code that silently changes the contract. |
| Specification and route ambiguity | Key operations by HTTP method and normalized path, retain operation ID as a separate index, and return explicit ambiguity diagnostics. Avoid inferring undocumented ASP.NET route constraints or relying on enumeration order. |
| Unsafe remote sources and resource exhaustion | Limit size and time, honor cancellation, revalidate redirects, and control external references under an explicit policy. Keep private-network access under caller control when hosted. Avoid forwarding credentials between hosts or including sensitive values in diagnostics. |
| Incorrect serialization or response handling | Encode path segments and query values according to their location, use declared media types, and branch on response status before reading a payload. Test bodyless successes and document/runtime mismatches independently. |
| Template trust and non-deterministic output | Treat templates as trusted local inputs, expose only the generation model, and bound includes to the selected template directory. Use deterministic naming, collision handling, and file output rules. |
| Tests that depend on time, server addresses, or shared state | Use isolated SampleApi instances or reset state, build addresses from the test host, and assert schema and behavior independently of random values and timestamps. Compile snippets against .NET 10 reference assemblies to catch missing APIs and type errors. |

## Dependency decisions

| Package | Proposed placement | Need |
| --- | --- | --- |
| `Microsoft.OpenApi.YamlReader` | `ApiEmmet.Core` | Installed for YAML ingestion and aligned with Core's OpenAPI.NET version. [NuGet package](https://www.nuget.org/packages/Microsoft.OpenApi.YamlReader/3.11.1) |
| `Microsoft.CodeAnalysis.CSharp` | `ApiEmmet.UnitTests` | Installed for Roslyn compilation against .NET 10 reference assemblies. [NuGet package](https://www.nuget.org/packages/Microsoft.CodeAnalysis.CSharp) |
| `StreamJsonRpc` | `ApiEmmet.Server` | Owns JSON-RPC dispatch, serialization, and cancellation. The server adds bounded Content-Length framing and process lifecycle handling. [NuGet package](https://www.nuget.org/packages/StreamJsonRpc/2.26.150) |
| `Microsoft.AspNetCore.Mvc.Testing` | Future integration test project if using `WebApplicationFactory` | Optional. Use a compatible 10.x version for an in-process SampleApi host, and keep it out of Core. A separately launched SampleApi tested over HTTP can use the existing framework libraries and avoid the 2.x/3.x dependency overlap. [ASP.NET Core integration testing](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests?view=aspnetcore-10.0) |

The current .NET libraries cover HTTP, file access, cancellation, and JSON serialization. Use existing Scriban and xUnit references. Defer CLI parsing, dependency injection packages, and IDE SDK dependencies until a concrete consumer needs them.
