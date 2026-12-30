# API Emmet JSON-RPC protocol

API Emmet Server exposes protocol version **1** through JSON-RPC 2.0 over standard input and output. The same protocol is intended for VS Code, Visual Studio, and other clients. [JSON-RPC 2.0 specification](https://www.jsonrpc.org/specification)

## Start the server

From the repository root, build first, then launch the built assembly as a child process with stdin, stdout, and stderr redirected separately. A client can use an absolute path to the DLL from any working directory.

~~~sh
dotnet build ApiEmmet.sln
dotnet src/ApiEmmet.Server/bin/Debug/net10.0/ApiEmmet.Server.dll
~~~

Run the same DLL with `--help` to see startup options on stderr. By default only local paths are accepted. Pass `--allow-remote` at process startup to allow unauthenticated HTTPS specification downloads.

## Framing and serialization

Each message starts with ASCII `Content-Length: N\r\n\r\n` followed by exactly `N` bytes of UTF-8 JSON without a BOM. The length counts bytes in the body alone. Header names are case-insensitive. An optional `Content-Type` header may specify UTF-8. The server writes a `Content-Length` header on every response. There is no newline delimiter after a body.

For example, the following frame uses CRLF for the two header line breaks. Its body is `77` bytes.

~~~text
Content-Length: 77

{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":1}}
~~~

- Use `"jsonrpc":"2.0"` and a unique request ID. IDs are strings or signed 64-bit integers. Responses can arrive out of order, so clients must correlate by ID.
- All parameters are named JSON objects. Use `{}` when calling an operation with only optional object fields. Omit `params` for `api/list`, `profile/list`, `template/list`, and `shutdown`. Property names use camelCase, and optional values may be omitted. The server omits null result fields. Arrays such as `diagnostics` are present even when empty.
- Send `initialize` as a request with `protocolVersion: 1` and wait for its response before using other methods. Send `shutdown` as a request and wait for the acknowledgment. The server flushes it before exiting. EOF on stdin also ends the session.
- Cancel outstanding work with the `$/cancelRequest` notification and `{"id":<request-id>}` in `params`. Cancellation can race with successful completion. When cancellation is acknowledged, the original request receives error `-32800`.
- Malformed JSON in a correctly framed body returns `-32700`, and an invalid envelope returns `-32600`. The server can read the next frame. Invalid, incomplete, or oversized framing ends the connection and reports the transport failure on stderr. Protocol v1 uses one request or notification per frame. Batch arrays return `-32600`.

## Methods

Aliases, operation IDs, and route matching follow Core's case-insensitive lookup. Filters named `query` search operation IDs and paths, with exact matches before prefix and substring matches. Endpoint listing is ordered by alias, path, then method. An endpoint identity contains `alias`, `method`, `path`, and an optional `operationId`.

| Method | Parameters | Result |
| --- | --- | --- |
| `initialize` | `protocolVersion` | `protocolVersion`, `serverName`, and `capabilities`, including load policy and limits |
| `api/load` | `alias` and exactly one of `path` or `url` | `api` summary and parse `diagnostics` |
| `api/list` | Omit | `apis` summaries |
| `api/reload` | `alias` | Refreshed `api` and parse `diagnostics`. Failure preserves the previous revision. |
| `api/unload` | `alias` | Removed `alias` |
| `endpoint/list` | Optional `alias`, `offset`, `limit` | `endpoints`, `total`, and `nextOffset` when another page exists |
| `endpoint/search` | Optional `query`, `alias`, `method`, `limit` | Ranked `endpoints` |
| `endpoint/inspect` | `method`, one of `operationId` or `path`, optional `alias` | `endpoint` summary, description, parameters (including optional normalized `description`), request-body metadata, responses, and authentication alternatives |
| `abbreviation/validate` | `abbreviation`, optional `alias`, `template`, `includeDtos` and `generationOptions` | `valid`, optional `endpoint` and `template`, `diagnostics`, and ambiguous `candidates` |
| `abbreviation/suggest` | Optional `query`, `alias`, `method`, `template`, `limit` | `suggestions` with complete replacement `abbreviation` strings and endpoint summaries |
| `abbreviation/expand` | `abbreviation`, optional `alias`, `template`, `includeDtos`, `dtoOptions`, and `generationOptions` | `code`, `template`, optional `endpoint` identity, `diagnostics`, and `files` for DTO modes |
| `security/list` | Optional `alias`, `offset`, `limit` | `schemes` with API aliases, scheme metadata, OAuth flows and scopes, `strategies`, `total`, and optional `nextOffset` |
| `schema/list` | Optional `alias`, `offset`, `limit` | `schemas`, `total`, and optional `nextOffset` |
| `schema/search` | Optional `alias`, `query`, `offset`, `limit` | Same page shape as `schema/list`, filtered by exact, prefix, or substring name match |
| `schema/inspect` | `alias`, `schema` name or pointer | Component metadata, declared property names and required flags, and composition flags |
| `schema/generate` | `alias`, `schema`, optional `options` | `files` and `diagnostics` |
| `schema/generateDependencies` | `abbreviation`, optional `alias`, `scope`, `options`, `includeMethod`, and method `generationOptions` | `files` and `diagnostics` |
| `schema/generateSelected` | `alias`, `schemas` (1–64 distinct names or keys), optional `options` | One shared dependency traversal returning `files` and `diagnostics`. Unknown or duplicate roots fail. Older v1 peers may lack this method. Never substitute Generate All. |
| `schema/generateAll` | `alias`, optional `options` | `files` for supported named and inline DTOs and `diagnostics` for unsupported schemas |
| `template/list` | Omit | `templates` and `defaultTemplate` |
| `shutdown` | Omit | `shuttingDown: true`, then process exit |

The API summary contains `alias`, `title`, `version`, `sourceKind` (`file` or `url`), `endpointCount`, and `revision`. Revisions increase on each successful load or reload in a session. Relative `path` values resolve from the server's working directory. Alias names cannot contain colons, whitespace, or control characters.

Lists default to 50. Endpoint search and abbreviation suggestions default to 25. For schema/search, specify the limit explicitly as described in the interoperability checklist. Limits range from 1 to 200, and offset defaults to 0. Keep an offset only while the API inventory is unchanged. For autocomplete, send the operation ID or route fragment as `query` along with any method or alias already selected. Suggestions may be fewer than the requested limit if a selector cannot be encoded or would be ambiguous.

Endpoint summaries include `generation.supported` and `generation.diagnostics`. These describe the bundled C# projection for the operation, independent of which template is chosen. A successful `abbreviation/validate` means syntax, template selection, and endpoint resolution passed. Check `endpoint.generation.supported` before offering an expansion. Schema metadata reports declared types, format, and reference pointers when present.

The `template` parameter overrides a template embedded in the abbreviation. If both are omitted, the server uses `csharp-service`. Select names from `template/list`. A separate `alias` may scope an unqualified abbreviation and must agree with an alias already in the abbreviation.

### File transfer capability

Servers advertising `capabilities.fileTransferGeneration: true` include `upload` and `download` flags in endpoint summaries and `transfer` in request and response media entries from `endpoint/inspect`. Media entries describe their `kind`, `supported` status, optional `diagnostic`, and form `fields` with requiredness, collection information, and part media types. Schema metadata includes declared content encoding and content media type when present. Inspection also lists supported ownership and download strategies.

Method `generationOptions` accept `requestMediaType`, `responseMediaType`, `streamOwnership` (`preserve` or `transfer`), `downloadStrategy` (`destination` or `owned`), `includeDownloadMetadata`, and `fileInputName`. Existing method expansion returns its source in `code` and an optional `supportFiles` array containing the companion filename and source. Combined DTO expansion puts all generated source in its existing `files` array. These fields contain C# source and metadata. The RPC connection does not carry file contents.

~~~json
{"jsonrpc":"2.0","id":13,"method":"abbreviation/expand","params":{"abbreviation":"api:transfers:GET:DownloadPdf:csharp-service","generationOptions":{"responseMediaType":"application/pdf","downloadStrategy":"owned","includeDownloadMetadata":true}}}
~~~

### Header and authentication capability

Servers advertising `capabilities.authenticationGeneration: true` support `security/list` and method generation options. `endpoint/inspect` includes effective header parameters and each security alternative's zero-based `index`, `anonymous`, `providerSupported`, `requirements`, and `diagnostics`. Requirements contain scheme IDs and required scopes. Security catalogs include OAuth authorization and token URLs with sensitive URI parts removed.

`generationOptions.authentication` accepts `requestCallback` (default), `httpClientHandler`, or `credentialProvider`. In provider mode, use `authenticationAlternative` for the zero-based alternative index and `credentialProviderName` for an optional generated C# identifier. `includeOptionalHeaders` defaults to true. These options configure generated code. Credential values are supplied by the generated application outside RPC. Protocol version 1 and previously valid requests continue to work.

~~~json
{"jsonrpc":"2.0","id":11,"method":"security/list","params":{"alias":"registry"}}
{"jsonrpc":"2.0","id":12,"method":"abbreviation/expand","params":{"abbreviation":"api:registry:POST:Publish:csharp-service","includeDtos":true,"generationOptions":{"authentication":"credentialProvider","authenticationAlternative":0,"includeOptionalHeaders":false}}}
~~~

### DTO capability

Servers that support these additive methods advertise `capabilities.dtoGeneration: true` while retaining protocol version 1. Older requests retain their original output. Each generated file contains `fileName` and `code`. For DTO abbreviations, `code` mirrors the first file and is empty when there are no files. Use `files` to preview or save all output. Model-only expansion omits the endpoint identity.

DTO options accept `namespace`, `suffix`, `naming` (`pascalCase` or `preserve`), `collection` (`array` or `list`), `layout` (`singleFile` or `multipleFiles`), `xmlDocumentation`, and `serializationAttributes`. Dependency scope accepts `request`, `response`, or `all`. When `includeMethod` is true, the service method determines its own JSON DTO dependencies. Schema generation returns projection errors in the result's diagnostics so clients can handle partial `generateAll` output. The server leaves file writes to the client. [DTO workflow](dto-generation.md)

~~~json
{"jsonrpc":"2.0","id":7,"method":"schema/generate","params":{"alias":"weather","schema":"WeatherForecast","options":{"namespace":"Weather.Client","layout":"multipleFiles"}}}
{"jsonrpc":"2.0","id":7,"result":{"files":[{"fileName":"WeatherForecast.cs","code":"// Generated C# omitted here\n"}],"diagnostics":[]}}
{"jsonrpc":"2.0","id":8,"method":"abbreviation/expand","params":{"abbreviation":"api:weather:GET:GetWeatherForecast:csharp-service:with-dtos"}}
~~~

## Examples

The examples below show JSON bodies. Clients must frame each body before writing it to stdin.

**Initialize response**

~~~json
{"jsonrpc":"2.0","id":1,"result":{"protocolVersion":1,"serverName":"ApiEmmet.Server","capabilities":{"remoteLoading":false,"maxSpecificationBytes":16777216,"maxMessageBytes":1048576,"httpTimeoutSeconds":15,"maxApis":32,"dtoGeneration":true,"authenticationGeneration":true,"fileTransferGeneration":true,"generationProfiles":true,"templatePacks":true,"templateContextVersion":1}}}
~~~

**Load the captured SampleApi specification**

~~~json
{"jsonrpc":"2.0","id":2,"method":"api/load","params":{"alias":"weather","path":"tests/ApiEmmet.UnitTests/Fixtures/SampleApi.openapi.json"}}
{"jsonrpc":"2.0","id":2,"result":{"api":{"alias":"weather","title":"SampleApi | v1","version":"1.0.0","sourceKind":"file","endpointCount":27,"revision":1},"diagnostics":[]}}
~~~

**Autocomplete**

~~~json
{"jsonrpc":"2.0","id":3,"method":"abbreviation/suggest","params":{"alias":"weather","method":"GET","query":"GetAlertSever","template":"csharp-inline"}}
{"jsonrpc":"2.0","id":3,"result":{"suggestions":[{"abbreviation":"api:weather:GET:GetAlertSeverities:csharp-inline","endpoint":{"identity":{"alias":"weather","method":"GET","path":"/api/alerts/severities","operationId":"GetAlertSeverities"},"tags":["Alerts"],"generation":{"supported":true,"diagnostics":[]}}}]}}
~~~

**Expand an abbreviation**

~~~json
{"jsonrpc":"2.0","id":4,"method":"abbreviation/expand","params":{"abbreviation":"api:weather:GET:GetAlertSeverities:csharp-inline"}}
~~~

The response below abbreviates the generated C#. The client can preview `result.code` independently of `result.diagnostics`.

~~~json
{"jsonrpc":"2.0","id":4,"result":{"code":"// Generated C# omitted here\n","template":"csharp-inline","endpoint":{"alias":"weather","method":"GET","path":"/api/alerts/severities","operationId":"GetAlertSeverities"},"diagnostics":[]}}
~~~

**Application error**

~~~json
{"jsonrpc":"2.0","id":5,"method":"api/reload","params":{"alias":"missing"}}
{"jsonrpc":"2.0","id":5,"error":{"code":-32000,"message":"That API alias is not loaded.","data":{"code":"apiNotFound","diagnostics":[]}}}
~~~

**Shutdown**

~~~json
{"jsonrpc":"2.0","id":6,"method":"shutdown"}
{"jsonrpc":"2.0","id":6,"result":{"shuttingDown":true}}
~~~

## Errors and diagnostics

Use the numeric JSON-RPC code to classify protocol errors and `error.data.code` where present to classify operation errors. `-32601` is an unknown method and `-32602` indicates invalid arguments. Application errors use `-32000` with a symbolic code such as `notInitialized`, `invalidSpecification`, `apiNotFound`, `remoteDisabled`, `specificationTooLarge`, or `generationFailed`. Ambiguous lookup errors may contain `data.candidates`. Diagnostics contain `code`, `severity`, `message`, and an optional `pointer`. Core redacts diagnostic URI credentials and query values.

The client should present structured diagnostic messages to the user. Treat diagnostic text and OpenAPI metadata as untrusted text. Keep stderr logging separate from the protocol decoder. For process policy and editor safeguards, see [server architecture](server-architecture.md).

## Profiles and packs

Protocol version 1 advertises `generationProfiles`, `templatePacks` and `templateContextVersion: 1`. Existing calls with no selection use the modern profile. The original `template/list` still returns selectable entry names.

| Method | Parameters | Result |
| --- | --- | --- |
| `profile/list` | Omit | Array of complete profile descriptors, including mappings, capabilities, framework references and dependencies |
| `profile/detect` | `projects` array of literal project XML strings | Optional `suggested` profile ID, `candidates` and string `diagnostics` |
| `template/packs`, `template/validate`, `template/reload` | Optional `directories` array of authorized absolute local pack roots | `packs` array of directory and manifest pairs plus string `diagnostics`. Reload invalidates the built-in cache. Send the directories again when generating. |
| `template/scaffold` | New `id`, optional source `profile`, `displayName` (1–100 characters, no controls), `mode` (service, inline, dto or enum) | Complete pack-relative text map. Omitting new fields preserves the original ID label and modes. DTO and enum modes travel together. No writes. Clients must validate all paths and create exclusively. |
| `template/preview` | Same as `abbreviation/expand` | Same generated text, diagnostics and optional supporting files. No server-side writes or execution. |

Pass the following parameters to preview a loaded endpoint. Use the same `selection` under `dtoOptions` for schema abbreviations or under `options` for schema generation. For a custom pack add `pack`, `directories` and optional string-valued `options` to the selection. Incompatible profile, serializer or pack choices return generation diagnostics.

~~~json
{
  "abbreviation": "api:weather:GET:GetAlertSeverities:csharp-service",
  "generationOptions": {
    "selection": { "profile": "csharp-net472", "serializer": "Newtonsoft.Json" }
  }
}
~~~

See [template packs](template-packs.md) for limits and the authorization model.

## Host interoperability · 2026-12-27

Negotiate version 1 and check generationProfiles, templatePacks and templateContextVersion before sending explicit choices. Older clients can continue to omit them. Before sending a request count UTF-8 bytes of the serialized envelope, including escaped XML and request ID, against capabilities.maxMessageBytes. This limit applies to input. Over-limit framing terminates the connection. Keep responses correlated by ID even when previews complete out of order. Bound output in the receiving host separately.

A new process starts with an empty catalog. Do not assume remote approval persists across restarts. Check the diagnostics on successful DTO responses, which can have partial files. A valid abbreviation denotes resolution. Endpoint support summarizes the default projection and does not guarantee a custom pack or DTO graph will render.

The server remains stateless about selected packs. Reload clears cached installation templates for future requests. Custom directories are read again on each generation. Supply only explicitly trusted local directories. Never include credential values in generation options. Project detection receives project XML through the local pipe, so only send approved project files to a trusted backend.

## Shared v1 contract cases

13C.1 bounds serialized response bodies to 16 MiB. The server can reject excessive formatter reservations before serialization completes. A correlated -32603 replaces an oversized response. On a mutation discard that connection and reload explicitly because the mutation could already have committed. Both IDE readers bound headers to 4 KiB and response bytes to 16 MiB. The Node client retires the connection on deadline, write failure or an attempt to exceed 128 unanswered requests including locally canceled reads. These are local safeguards without new handshake fields.

The shared fixture now compares normalized UTF-8 source using codeSha256 for Courier request 13 (CRLF converted to LF), checks a selected root includes CargoAddress.cs, and checks a DTO starter display name. VS Code also checks the coupled dto and enum modes. No VS Code menu addition is implied.

The [fixture](../tests/ApiEmmet.UnitTests/Fixtures/protocol-v1.json) contains ordered exchanges for one fresh default process. Resolve paths from tests/ApiEmmet.UnitTests. Send only each request as compact UTF-8 JSON framed with its actual byte count. Match the response recursively on specified fields with exact array order and primitive types. Extra object members are allowed. An optional contains marker must occur in the serialized result. Preserve request ID type. The separate cancellation exchange requires an initialized remote-enabled **stub** with a pending download. Wait for handler entry, send the notification without an ID, then correlate the error with request 41. Never contact the placeholder host.

[ServerProtocolTests](../tests/ApiEmmet.UnitTests/ServerProtocolTests.cs) checks raw envelopes and cancellation. [The TypeScript client](../extensions/vscode/test/backend.test.ts) manages lifecycle and IDs internally, exercises result projections and maps the application error. Future clients should run both envelope and adapter assertions. The fixture samples the wire contract, not complete generated source.

### Interoperability checklist

The methods and profiles tables inventory all 27 registered RPC names. Initialization and shutdown bound a session. Basic clients require api load/list/reload/unload, endpoint list/search/inspect, template/list and abbreviation suggest/validate/expand for the full basic workflow. Gate schema operations and combined output on dtoGeneration, security/list and provider options on authenticationGeneration, media and ownership options on fileTransferGeneration, profile operations on generationProfiles and pack operations on templatePacks and a compatible templateContextVersion. The current editor requires both profile and pack flags for explicit selections. Missing optional support disables that UI. Never silently downgrade an explicit request. Pass explicit page limits, particularly for schema/search where a supplied object uses the schema list record default of 50 and omitted parameters use 25.

Default incoming body 1 MiB, header 4096 bytes, spec 16 MiB, aliases 32, HTTP 15 s. Read advertised limits on every start. There is no negotiated response ceiling or per-request deadline field. Hosts enforce their own deadlines and receive limits. Cancel superseded reads and ignore late responses. If a mutation times out, retire the uncertain session. Cancellation is best effort.

Common symbolic errors by recovery action are listed below. Treat unknown codes as failures and preserve sanitized diagnostics.

- Reinitialize or replace the process for notInitialized, protocolVersionUnsupported or shuttingDown.
- Correct inputs for invalidParams, invalidAbbreviation, endpointResolutionFailed, schemaNotFound, generationFailed or templatesUnavailable.
- Refresh inventory for apiNotFound, aliasInUse or apiLimitReached.
- Review policy or source for remoteDisabled, remoteUrlRejected, redirectRejected, sourceUnreadable, downloadFailed, downloadTimeout, specificationTooLarge or invalidSpecification. Never widen permissions automatically.
