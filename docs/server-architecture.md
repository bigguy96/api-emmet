# API Emmet server architecture

`ApiEmmet.Server` is a .NET 10 console process that exposes the existing Core engine to tools. It has no IDE dependencies and listens only on standard input and output. See the [protocol contract and startup instructions](json-rpc-protocol.md).

## Request flow

1. `StdioMessageHandler` reads bounded, Content-Length-framed UTF-8 messages and writes framed responses. It can recover from invalid content after a complete frame. StreamJsonRpc handles method dispatch, named parameter binding, response serialization, and request cancellation. [StreamJsonRpc protocol extensibility](https://microsoft.github.io/vs-streamjsonrpc/docs/extensibility.html)
2. `ServerRpc` maps versioned request and response records to a session-scoped `ApiCatalog`. It calls Core for alias and method validation, endpoint resolution and ranking, and abbreviation parsing.
3. `SpecificationLoader` enforces process policy and reads the selected source into a bounded stream. Core parses and normalizes the JSON or YAML and redacts its diagnostics. The source descriptor is retained in memory so that reload can reopen it.
4. The catalog publishes a new snapshot only after a load or reload succeeds and cancellation has been checked. Writes are serialized. Readers use a consistent snapshot and its endpoint resolver, so a failed or canceled reload leaves the previous revision available. Unload removes the document and invalidates the old index for later requests.
5. Endpoint summaries use the C# generator's projection check. A supported endpoint can still fail when resolving DTO dependencies or applying a selected pack. Expansion passes generation options to Core and returns source as text. The server never writes, compiles or executes generated code.

`Program` reserves the raw stdout stream for framing and directs incidental console output to stderr. Expected failures return structured JSON-RPC errors or validation diagnostics. Unexpected handler errors and connection failures log a fixed summary to stderr, without dumping requests or exceptions. The server flushes the successful shutdown response before disposing the RPC connection. Connection closure cancels outstanding requests.

## Loading policy and resource limits

| Control | Policy |
| --- | --- |
| Local input | Enabled by default. Clients supply a filesystem path. Relative paths resolve against the server's working directory. Explicit UNC paths, device path prefixes, and `file:` URIs are refused. The server runs with the caller's filesystem permissions and does not sandbox file resolution or classify mapped drives. |
| Remote opt-in | `--allow-remote` is a process startup flag, with no per-request override. Accepts well-formed absolute HTTPS URLs with normal certificate validation. URLs with user information, queries, or fragments are rejected. A client cannot supply authentication headers. Cookies, default HTTP credentials, and redirected downloads are disabled. |
| Remote destinations | The opt-in covers the explicitly requested HTTPS address. The server does not filter DNS results, private ranges, or particular hosts. A client that supports downloads must apply its destination policy before starting an opted-in process and before sending a URL. |
| HTTP download time | `--http-timeout-seconds` defaults to 15 and ranges from 1 to 300. The deadline covers response headers and body reads. Client cancellation also reaches the download. |
| Spec size | `--max-spec-bytes` defaults to 16 MiB and allows values from 1 byte to 256 MiB. A known length is checked early. The byte count is also checked as content is read. The byte limit is distinct from the normalized model's memory footprint. |
| Frame and catalog size | Incoming headers are limited to 4 KiB. `--max-message-bytes` defaults to 1 MiB and allows up to 16 MiB. `--max-apis` defaults to 32 aliases and allows up to 256. Endpoint responses are paged or result-limited. |
| References and templates | Core's external OpenAPI reference loading is disabled. Clients can supply local pack directories and must authorize them before discovery, validation, reload or generation. Core checks paths and permits restricted literal includes within a pack. Validation reads files and does not grant trust. See [template restrictions](template-packs.md#configuration-and-trust). |
| Credential handling | The server does not collect or persist credentials. It omits source paths and URLs from API summaries, publishes schema metadata without examples or default values, and inherits Core's URI diagnostic redaction. Descriptions or other user-supplied metadata can contain arbitrary text. Use specifications without embedded secrets. |

## Guidance for future IDE hosts

- Launch the server from a trusted installation with explicit arguments and separate pipes. Avoid shell interpolation for startup arguments and avoid mixing stderr with the JSON-RPC stream.
- Apply the editor's workspace trust policy before reading workspace-defined paths or configuration, enabling remote loading, or selecting files outside the allowed scope. Resolve and check paths, including links, in the client. Ask for a user action before new external fetches, and enforce a host or destination policy appropriate to the editor. [VS Code Workspace Trust extension guide](https://code.visualstudio.com/api/extension-guides/workspace-trust)
- Preserve in-flight request IDs and forward editor cancellation with `$/cancelRequest`. On workspace close, send `shutdown` and wait for its acknowledged exit. Close stdin or terminate the child if graceful shutdown cannot finish.
- Treat diagnostic strings and metadata as untrusted display text. Preview generated source, and apply insertions through the editor's normal review and undo mechanisms. Keep source URLs and diagnostics out of telemetry unless they satisfy the editor's privacy policy.

## Current boundaries

The server uses an in-memory cache and explicit reload. File watching, persistent catalogs, remote reference loading and credential acquisition remain outside protocol v1. The server can generate credential-provider code and accept explicitly authorized template pack roots. See [profile and pack methods](json-rpc-protocol.md#profiles-and-packs). It exposes C# generation supported by the existing Core generator. The [validation report](validation-report.md) describes the generator's remaining OpenAPI limitations. The test suite exercises the wire protocol through child processes and checks remote timeout and cancellation using a controlled HTTP handler.
