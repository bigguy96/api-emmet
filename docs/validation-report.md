# API Emmet validation report

This report records the baseline at `8cc2a34` and the follow-up verification for fixes V-01 through V-05. The baseline was reviewed against the [implementation plan](implementation-plan.md). The root `AGENTS.md` was missing at the start of the follow-up and has been added using the previously established [development instructions](../AGENTS.md). The live specification, generated outputs, and test logs are under the ignored `artifacts/validation-8cc2a34/` directory.

## Result

The baseline passed 83 tests and exposed **25 paths and 27 operations**. The subscription collection exposes GET and POST, and the subscription item exposes GET and DELETE. The follow-up reran the complete workflow and added a repeatable [live integration test](../tests/ApiEmmet.UnitTests/SampleApiIntegrationTests.cs). Both templates generated successfully for all 27 operations. Roslyn compiled all **54 C# outputs** with nullable checking and warnings treated as errors. The standalone run executed all 27 generated service methods, one inline variant, and three expected HTTP failures.

Four targeted failures and two discrepancies in the SampleApi contract were identified in the baseline. The follow-up addresses those findings with redaction and path-validation regressions, reference and naming compilation tests, and live checks for the PATCH and creation metadata.

## Build and test evidence

| Check | Result | Evidence |
| --- | --- | --- |
| Solution build | **Pass** | `dotnet build ApiEmmet.sln --disable-build-servers --tl:off -m:1` built all five projects with 0 warnings and 0 errors. |
| Automated tests | **Pass** | `dotnet test ApiEmmet.sln --no-build --no-restore --disable-build-servers --tl:off -m:1` ran 103 cases with 0 failures and 0 skips. The follow-up TRX is `artifacts/validation-8cc2a34/fix-test-results/fixes.trx`. The baseline TRX is retained separately. |
| Dependency audit | **Baseline pass** | `dotnet list ApiEmmet.sln package --vulnerable --include-transitive --no-restore` reported no known vulnerable packages from the configured sources. The fixes added no packages. |
| Actual OpenAPI document | **Pass** | Development SampleApi returned HTTP 200 for `/openapi/v1.json` with OpenAPI 3.1.1. All 27 method, path, and operation-ID triples matched the implementation plan exactly. |
| CLI using the live document | **Pass** | `validate` accepted the document, `list` matched all 27 triples, `inspect` showed the PATCH operation's parameter, body and responses, and `templates` returned both shipped templates. `expand` used the live URL for service methods and the captured response file for inline snippets. |
| Working-directory independence | **Pass** | Invoked the built CLI from the repository root, `src/ApiEmmet.Cli`, and an unrelated directory with spaces in its name. Relative specification paths, HTTP inspection, and bundled template discovery worked in all three. Relative output was created in the calling directory. |
| Published CLI | **Baseline pass** | The framework-dependent published app found both templates and generated `GetAlertSeverities` from the captured specification when invoked outside the project directory. The follow-up repeated working-directory checks with the built CLI. |
| Live-spec Roslyn compilation | **Pass** | SDK 10.0.404 Roslyn, C# 14, the .NET 10.0.15 reference pack, nullable enabled, and warnings as errors. Used the existing DTO definitions and wrapped inline snippets in methods with the matching arguments. Compiled 27 service methods and 27 wrapped inline snippets in one assembly. |
| Generated HTTP requests | **Pass** | 27 service methods and one representative inline GET passed; three expected HTTP failures also passed their assertions. The harness recorded actual status codes and asserted response values and mutation effects. |
| Focused regression probes | **Pass** | Tests assert URI redaction with synthetic markers, structured path-validation errors, supported reference narrowing and unsupported sibling diagnostics, and collision-free multi-method compilation with reversed operation order. |
| Repeatable live integration | **Pass** | The test starts SampleApi in a child process, verifies its actual document and CLI inventory, compiles all 54 outputs, exercises creation and a PATCH with an omitted property, then executes a generated read and delete. |
| Remaining inline live executions | **Skipped** | 26 inline variants compiled. The representative inline GET ran live, and the equivalent service method ran live for every operation. |
| Live authenticated API and cross-platform runs | **Skipped** | SampleApi declares no security requirements, so auth was checked with authored specs and a stub HTTP handler. Build, CLI, and execution were verified on Windows with .NET and ASP.NET Core 10.0.15. Linux, macOS, and a VS Code extension host were outside the executed matrix. |

The baseline capture is in `artifacts/validation-8cc2a34/live-21f7f375/`. The final follow-up capture is in `artifacts/validation-8cc2a34/live-131d5b05/` and contains the raw OpenAPI response, both generated templates, compiler log, and HTTP execution log. Its SHA-256 is `0A5A9070BC260AD69DF4051086FD1A32FB476B3B401F3A042466583D15343054`. The response includes the private host's ephemeral address. Subscription mutations used a record created and deleted on that private instance.

## Live endpoint coverage

**Pass / Pass** means the listed operation generated successfully in both `csharp-service` and `csharp-inline` and both forms compiled. The last column records the executed service method. The alert-severities inline snippet also executed successfully.

| Method and path | Operation ID | Generation / Roslyn | Live execution |
| --- | --- | --- | --- |
| `GET /WeatherForecast` | `GetWeatherForecast` | Pass / Pass | **200** · five forecasts deserialized |
| `GET /api/locations` | `GetLocations` | Pass / Pass | **200** · text query returned Toronto |
| `GET /api/locations/{id}` | `GetLocation` | Pass / Pass | **200** · Toronto with nested Canadian country data |
| `GET /api/locations/countries` | `GetLocationCountries` | Pass / Pass | **200** · country collection included Canada |
| `GET /api/locations/countries/{countryCode}` | `GetLocationsByCountry` | Pass / Pass | **200** · result contained only the requested country |
| `GET /api/locations/nearby` | `GetNearbyLocations` | Pass / Pass | **200** · numeric queries returned Toronto within the radius |
| `GET /api/locations/{id}/conditions` | `GetLocationConditions` | Pass / Pass | **200** · conditions summary present |
| `GET /api/locations/{id}/forecast/daily` | `GetLocationDailyForecast` | Pass / Pass | **200** · five ordered `DateOnly` forecasts |
| `GET /api/locations/{id}/forecast/hourly` | `GetLocationHourlyForecast` | Pass / Pass | **200** · 12 ordered `DateTimeOffset` forecasts |
| `GET /api/locations/{id}/forecast/summary` | `GetLocationForecastSummary` | Pass / Pass | **200** · start and end dates deserialized in order |
| `GET /api/alerts` | `GetAlerts` | Pass / Pass | **200** · location and string-enum filters both applied |
| `GET /api/alerts/{id}` | `GetAlertById` | Pass / Pass | **200** · returned the requested alert |
| `GET /api/alerts/active` | `GetActiveAlerts` | Pass / Pass | **200** · active collection included the seeded alert |
| `GET /api/alerts/history` | `GetAlertHistory` | Pass / Pass | **200** · history included the seeded expired alert |
| `GET /api/alerts/severities` | `GetAlertSeverities` | Pass / Pass | **200** · service and inline string arrays both included `Warning` |
| `GET /api/alerts/summary` | `GetAlertSummary` | Pass / Pass | **200** · nested category counts matched the total |
| `GET /api/alerts/{id}/advice` | `GetAlertAdvice` | Pass / Pass | **200** · advice for the requested alert contained instructions |
| `GET /api/alerts/{id}/timeline` | `GetAlertTimeline` | Pass / Pass | **200** · two events for the requested alert |
| `GET /api/subscriptions` | `ListSubscriptions` | Pass / Pass | **200** · two seeded subscriptions |
| `GET /api/subscriptions/{id}` | `GetSubscription` | Pass / Pass | **200** · read back the subscription created by the harness |
| `GET /api/subscriptions/summary` | `GetSubscriptionSummary` | Pass / Pass | **200** · active and paused counts matched the total |
| `POST /api/subscriptions` | `CreateSubscription` | Pass / Pass | **201** · JSON body persisted, and the server returned a `Location` header |
| `PUT /api/subscriptions/{id}/location` | `ChangeSubscriptionLocation` | Pass / Pass | **200** · location changed to Vancouver |
| `PATCH /api/subscriptions/{id}/preferences` | `UpdateSubscriptionPreferences` | Pass / Pass | **200** · one preference changed and the other remained set |
| `POST /api/subscriptions/{id}/pause` | `PauseSubscription` | Pass / Pass | **200** · state changed to paused without a request body |
| `POST /api/subscriptions/{id}/resume` | `ResumeSubscription` | Pass / Pass | **200** · state changed to active without a request body |
| `DELETE /api/subscriptions/{id}` | `DeleteSubscription` | Pass / Pass | **204** · completed without deserialization; follow-up GET returned the expected **404** |

Invalid latitude produced the expected **400** and preserved `HttpRequestException.StatusCode`. A missing location containing a slash, space, and question mark produced the expected **404**. The outgoing path was `/api/locations/a%2Fb%20%3F`, confirming that the value stayed in one encoded path segment.

## Component review

| Component | Assessment |
| --- | --- |
| [OpenAPI loading and normalization](../src/ApiEmmet.Core/OpenApi) | The stream, file, and HTTP entry points return redacted, structured diagnostics. OpenAPI.NET types stay behind Core's normalized contract. Internal schema references remain links, and reference siblings remain separate from the target. Effective path parameters are checked after operation overrides. Full OpenAPI and JSON Schema conformance remains outside the implemented subset. |
| [Abbreviation parsing and endpoint resolution](../src/ApiEmmet.Core/Abbreviations) | Parsing produces typed selectors without invoking code generation. The method and API alias narrow lookups before ambiguity is reported. Existing tests cover missing IDs, shared routes, duplicate IDs, and stable suggestions. Case-insensitive lookup intentionally reports case-only collisions as ambiguous. Exact OpenAPI route templates can disambiguate operations without IDs. Generated C# identifiers require a separate collision policy. |
| [C# projection and Scriban generation](../src/ApiEmmet.Core/Generation) | Projection centralizes C# types and wire encodings. The service and inline templates share a request body, which reduces drift. Live and automated tests confirm scalar and collection results, invariant encoding, JSON writes, typed cancellation, handler injection, and empty responses. The generator expects consumer DTOs and an injected `HttpClient`, and different successful JSON shapes or unsupported serialization styles produce diagnostics. |
| [CLI](../src/ApiEmmet.Cli) | Command parsing, console presentation, and composition stay outside Core. Generated stdout is separate from diagnostic stderr, and exit codes distinguish usage errors, operation errors, and cancellation. Output is staged in the destination directory and moved into place without overwriting. Help and README match the tested workflow. The list and inspect formats are human-oriented and do not constitute an extension protocol. |
| [SampleApi](../samples/SampleApi) and [SampleConsumer](../samples/SampleConsumer) | SampleApi covers the supported verbs and payload shapes. Its OpenAPI.NET 2.x graph remains separate from Core's 3.x graph through process isolation. Live tests account for time-dependent forecasts and alerts. SampleConsumer remains a placeholder, and the integration test exercises generated code against the actual API. |
| [Automated tests](../tests/ApiEmmet.UnitTests) | Tests span parser, resolver, generator, and CLI behavior. The Roslyn fixture and live integration test compile with explicit .NET 10 reference assemblies. The live test checks that the captured fixture's inventory matches SampleApi, then compiles both template outputs for every live operation. |

## Security and contract checks

| Check | Result | Evidence |
| --- | --- | --- |
| Path and query encoding | **Pass** | Live path probe above. Automated tests verify invariant numeric formatting, escaped query names and values, repeated array keys, comma-separated arrays, omission of optional values, and rejection of dot segments. |
| Nullable types and schema references | **Pass for the supported subset** | Live DTOs covered nullable fields and preferences, dates, nested objects, and referenced collections. Tests exercise recursive links, reference nullability narrowing, and rejection of sibling constraints beyond the supported projection. |
| JSON bodies and response handling | **Pass for supported shapes** | Successful POST, PUT, PATCH, collection and object reads, 204 handling, and expected 400/404. Automated mixed typed/empty responses also passed. |
| Authentication and generated output | **Pass in synthetic checks** | Bearer metadata appeared in `inspect`, and generated code used the injected authentication callback. A dummy value placed in schema/auth metadata was absent from generated output. Unit tests exercised the callback, handler mode, media types, and cancellation. |
| Credential-bearing diagnostics | **Pass** | Follow-up tests confirm that URI credentials, relative or absolute query values, and an authorization token in a reader exception are redacted. The external-reference error still identifies the source pointer. |
| Template path traversal | **Pass for names and includes** | A parent-relative template name and a Scriban include targeting a benign sibling file were rejected without reading that file. Existing tests reject absolute paths, unsafe extensions, Windows device names, and stream syntax. |
| Template symbolic link | **Skipped** | Windows did not permit creating the test link in this session. Code inspection found a reparse-point check in the template loader. |

## Defects and fixes

Severities describe the original findings. Each row records the baseline failure and its follow-up verification.

| ID | Severity | Baseline finding | Implemented fix and verification |
| --- | --- | --- | --- |
| V-01 | **High** | Validation echoed a synthetic credential from an external `$ref` query string. | Centralized redaction at the parser result boundary covers reader errors, external-reference diagnostics, and the source string. Tests verify synthetic credentials are removed and the diagnostic pointer remains useful. [Redactor](../src/ApiEmmet.Core/OpenApi/OpenApiDiagnosticRedactor.cs) |
| V-02 | **Medium** | `validate` accepted a templated path whose operation had no matching path parameter. [OpenAPI path templating](https://spec.openapis.org/oas/v3.1.1.html#path-templating) | Normalization applies path inheritance and operation overrides before checking missing, extra, and nonrequired parameters. Tests verify diagnostic codes and pointers, including a required operation-level override. The original invalid specification now returns CLI exit 1. [Normalizer](../src/ApiEmmet.Core/OpenApi/OpenApiNormalizer.cs) |
| V-03 | **Medium** | A sibling `type: string` narrowing a referenced nullable string still generated `Task<string?>`. [OpenAPI Schema Object](https://spec.openapis.org/oas/v3.1.1.html#schema-object) · [JSON Schema reference semantics](https://json-schema.org/draft/2020-12/json-schema-core.html#section-8.2.3.1) | Reference siblings are preserved separately. Supported intersections narrow nullability without widening it. Other constraints, including retained keywords such as `prefixItems`, report an unsupported-generation diagnostic. [C# type mapper](../src/ApiEmmet.Core/Generation/CSharpTypeMapper.cs) |
| V-04 | **Medium** | Distinct operation IDs `get-item` and `get_item` produced duplicate methods and Roslyn error `CS0111`. | Operation names are assigned in stable method, route, and ID order. Numeric suffixes avoid naturally occurring names. A test reverses the operation ordering and compiles the generated methods together. Colliding DTO names report the affected components. [C# projection](../src/ApiEmmet.Core/Generation/CSharpProjection.cs) |
| V-05 | **Low** | The PATCH schema required both nullable properties, and the 201 creation response omitted its runtime `Location` header. | SampleApi emits both preferences as optional and nullable and declares the required `Location` response header with `uri-reference` format. The integration test compares the live contract to the returned `Location` and verifies a PATCH that omits one field. [SampleApi configuration](../samples/SampleApi/Program.cs) |

## Unsupported scenarios and coverage boundaries

| Area | Current boundary |
| --- | --- |
| Specification graph | External `$ref` loading is deliberately disabled. Full JSON Schema dialect evaluation, dynamic references, general type intersections, and composed or polymorphic DTO projection remain outside the supported generation subset. |
| Parameters and serialization | Generation supports simple path and form query parameters with scalar values or supported arrays. Header and cookie parameters can appear in metadata but are unsupported in generation. Matrix/label, deep-object, non-form query styles, and `allowReserved` are unsupported. |
| Request and response bodies | Concrete JSON media types are supported. Form fields, multipart, streaming/binary, native plain text, and XML lack templates. Different C# types across successful statuses are rejected. Optional nullable bodies cannot represent omission and explicit JSON null as separate caller choices. |
| HTTP surface | C# generation targets GET, POST, PUT, PATCH, and DELETE. Other methods may parse or resolve but have no shipped generation template. The generator does not project response headers or typed problem responses into return values. |
| Authentication | Generated code delegates to a caller-supplied callback or a configured handler. OAuth acquisition and refresh, credential storage, and selecting among advertised security alternatives belong to the caller. |
| Workflow | The consumer supplies DTO definitions and a base address. Server variables and server selection are not projected. The CLI has no stable machine-readable diagnostics/inspection output or shipped VS Code packaging. |
| Diagnostic redaction and naming | URI credentials, query values, and recognized credential assignments are redacted. Arbitrary secrets in unlabelled prose cannot be reliably distinguished from diagnostic text. Method suffixes are stable for the same operation set regardless of its ordering, and may change when the set changes. DTO names are scoped to one specification. |

## VS Code extension readiness

**Ready for a limited internal prototype using trusted, local OpenAPI specifications.** Core is independent of editor APIs, CLI output is separable from diagnostics, and the SampleApi workflow has automated integration coverage. A prototype can launch the CLI with structured arguments, expose selection and preview, and insert code after user review. Automatic remote ingestion and broad release still depend on the following work.

1. Define a versioned JSON contract for endpoint lookup, suggestions, and diagnostics, including locations, codes, and unsupported capabilities. Keep generated C# output separate.
2. Gate external URL fetches and custom templates on workspace trust and user action. Define redirect, file-size, and cancellation policy before automatic ingestion. [VS Code Workspace Trust for extension authors](https://code.visualstudio.com/api/extension-guides/workspace-trust)
3. Test packaging and executable discovery on Windows, macOS, and Linux, including paths with spaces and cancellation from the extension host.
