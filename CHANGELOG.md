
# Changelog

## Unreleased

- Added a shared Windows x64 packaging option, stricter archive checks and local installation instructions for the internal candidates.

- Visual Studio now rechecks the solution configuration and platform before insertion and reviewed file creation. Added accessible names for authorization details, generated source and starter contents, plus polite status updates.
- Extended installed VS Code crash and DTO destination checks, native Visual Studio probes and single-process resource tests. See [13C.2 host validation](docs/release-host-validation-report.md).

- Bounded server response serialization and VS Code framing, handled failed writes during cancellation, and rejected substituted DTO directories.
- Updated the private VSSDK MessagePack reference. Expanded protocol, TLS, interruption and resource regression tests. Protocol remains v1.

- Visual Studio 2026 internal 0.5.0 adds reviewed template roots, scaffolding, per-request HTTPS authorization, selected and all DTO generation and create-new output. The protocol adds schema/generateSelected and optional scaffold metadata. The test-only HTTPS server uses isolated trust.

- Visual Studio 2026 internal 0.4.0 detects supported C# project targets and adds authentication, header, media and transfer choices to explicit generation. Preview can return to configuration. Protocol v1 inspection now includes optional normalized parameter descriptions.

- Add native, solution-scoped Visual Studio C# abbreviation suggestions with optional automatic triggering, stale commit checks and explicit preview-based expansion. Tab and Enter retain their editor bindings.

- Add the internal Visual Studio 2026 MVP with per-file grants, catalog browsing, explicit C# profiles, built-in templates, read-only previews, DTOs and guarded single-transaction insertion. Restart clears local grants.

- Add the Visual Studio 2026 Windows x64 development foundation with explicit solution authorization, a local job-contained backend, bounded v1 client, four shell commands and an isolated editor probe.

- Document the proposed Visual Studio 2026 adapter and add shared JSON-RPC v1 contract fixtures for .NET and TypeScript. No production extension or protocol version change.

### Platform stabilization, December 27, 2026

- Validate custom packs and both C# output profiles across the CLI, server and extension. Reuse parsed installation templates until reload and revalidate configured roots per request.
- Avoid C# 7.3 helper naming collisions, bound schema traversal and reject linked loose-template roots. The default Core and CLI HTTP client now requires a final URL without redirects.
- Reject misapplied template CLI options, oversized editor requests and explicit profile choices on incompatible servers. Preserve the existing abbreviation grammar and protocol version 1.

- Generate multipart, raw binary, URL-encoded, and text requests, plus streaming downloads to caller-owned destinations or disposable results.
- Select media types and stream ownership from CLI flags, JSON-RPC generation options, or VS Code preview. Combined generation includes JSON DTOs and the shared transfer types.
- Add a separate SampleApi transfer document with synthetic PDF, ZIP, multipart, form, raw, and authenticated transfer examples.

- Generate required and optional request and content header arguments with simple-style serialization.
- Generate per-request authentication for Bearer, Basic, API keys, OAuth access tokens, and OpenID Connect through an asynchronous application credential provider.
- Inspect schemes, scopes, and security alternatives. Select authentication and optional headers in CLI expansion or VS Code preview.

- Generate C# DTOs from named schemas and endpoint requests and responses, including compatible compositions, recursive references, and enums with exact JSON values.
- Generate a service method with its DTOs. Choose a namespace and a combined document or individual files.
- Discover and inspect schemas through the CLI, JSON-RPC, and VS Code. Use schema abbreviations and completions, preview output, or save files with overwrite confirmation.

## 0.1.0

- Browse, search, and inspect OpenAPI endpoints across multiple aliases in VS Code.
- Expand API Emmet abbreviations into C# service methods or inline code.
- Load local JSON and YAML specifications, or approve HTTPS downloads from trusted workspaces.
- Install the extension as a platform-specific VSIX with its self-contained .NET 10 backend.
