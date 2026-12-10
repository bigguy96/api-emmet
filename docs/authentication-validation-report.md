# Header and authentication validation

The implementation keeps specification interpretation, header projection, and C# rendering in Core. The CLI, JSON-RPC host, and VS Code client pass typed generation options and present metadata. Existing method-only and DTO workflows use the same request template.

## Build and test results

| Check | Result |
| --- | --- |
| Baseline | 131 .NET tests and 21 extension tests passed before the change. The optional public HTTPS test was skipped. |
| `dotnet build ApiEmmet.sln` | Passed with zero warnings and zero errors on .NET SDK 10.0.405. |
| Complete .NET suite | 139 passed, zero failed or skipped. |
| TypeScript and ESLint | Passed. |
| Complete Node extension suite | 22 passed, zero failed. One public HTTPS test was skipped because no test URL was supplied. The local authorization and cancellation tests passed. |
| VS Code Development Host | The trusted SampleApi workflow and the API compatibility workflow passed in isolated profiles. |
| Windows x64 VSIX | Archive verification passed with the self-contained server and the new header and credential templates. Both locked npm installs reported zero vulnerabilities. |

The local package is `artifacts/vsix/api-emmet-0.1.0-win32-x64.vsix` (39,611,480 bytes). SHA-256 is `6608bacccecae83fd05841c24f15862ffa50e9b287361b5a4781adfbfa4d2027`.

## Coverage

| Area | Verification |
| --- | --- |
| Effective security | Synthetic YAML covers global bearer inheritance, operation overrides, a disabled security array, explicit anonymous alternatives, and both AND and OR requirements. |
| Schemes | Bearer token and UTF-8 Basic wire formats, header and query API keys, multiple cookie keys, OAuth flow metadata and scope propagation, and OpenID Connect access tokens. |
| Headers | Required and optional headers, case-insensitive inheritance and duplicate detection, scalar/array/flat-object serialization, both explode forms for objects, Boolean defaults, HTTP-date formatting, content headers, and ignored reserved OpenAPI definitions. |
| Failures | Unsupported schemes and header shapes, duplicate authorization, explicit header conflicts, malformed names and missing schemes, provider failures, missing credentials, cancellation, and injection attempts. |
| Credential boundaries | Synthetic example and URI markers are absent from generated code and RPC metadata. Mocked HTTP tests verify per-request credentials, query/cookie encoding, parallel calls, and generic failure messages. |
| Compilation | Roslyn compiles both service and inline templates, along with combined DTO output. Existing integration checks still compile all 27 live SampleApi operations. Compatibility fixtures now also compile Courier and Ledger operations that declare header parameters. |
| Redirect policy | Tests check that provider-mode code creates a redirect-disabled `SocketsHttpHandler`. Mocked HTTP requests verify an unsuccessful redirect status is returned as an exception and the request is sent once. |
| CLI and RPC | Tests verify discovery, effective metadata, required headers, strategy and alternative selection, DTO integration, and the existing callback default. |

## Installed extension

The Windows x64 VSIX passed an isolated installation outside the repository with `dotnet` absent from PATH. The test drove the native optional-header, authentication strategy, and alternative pickers on the synthetic Registry API. It used the selected options to generate a service method and DTOs through the bundled backend. The output included the required correlation header and the redirect-disabled transport. The Restricted Mode profile left the backend stopped, and uninstall and process cleanup passed.

## Remaining boundaries

- Provider-mode tests use synthetic values and mocked HTTP handlers. OAuth acquisition and refresh, OpenID discovery, real credential stores, and private services were outside this phase.
- The built-in provider transport creates an isolated HTTPS client per invocation. In callback and handler modes, the application supplies the client and controls its redirect and credential policies.
- Header serialization supports simple scalar, scalar array, and flat scalar object values. Nested objects, content-based headers, and non-simple styles produce diagnostics. Sending conditional headers does not change how generated methods classify successful response codes.
- String and numeric header defaults stay in the contract to avoid emitting spec-provided credential values. An optional Boolean default can be projected.
