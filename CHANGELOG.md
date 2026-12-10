
# Changelog

## Unreleased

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
