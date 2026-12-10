# File transfer validation

The implementation uses one Core media resolver for inspection and generation. Service, inline and combined DTO output use the same request, header and authentication templates. The generated support types use BCL streams and own only those resources transferred to them.

## Automated coverage

| Area | Evidence |
| --- | --- |
| Prior release baseline | The .NET solution built with zero warnings and errors. All 139 existing .NET tests passed before changes. |
| Original SampleApi | The existing `v1` document retains its 27 operations and existing JSON regression tests. |
| Live transfer document | The `transfers` document has 11 operations. Roslyn compiles both standalone templates and combined DTO output. The integration test sends a single PDF, multiple named attachments, a JSON multipart part, an 8 MiB non-seekable raw upload, a URL-encoded form, and an authenticated upload. It receives PDF, ZIP, text, and authenticated output and hashes the large 32 MiB download. It also checks a JSON error from the PDF endpoint. |
| Independent specifications | The Imaging Station multipart upload and TIFF download compile in both templates alongside the existing Archive, Courier, Ledger, and Policy compatibility cases. Synthetic OpenAPI 3.1 fixtures exercise missing binary schema declarations, content metadata, and text bodies. |
| Mocked HTTP | Multipart boundaries, wire field names, explicit media types, empty files, JSON parts, filename injection, stream ownership, response type mismatch, cancellation, partial copy failure, and disposable stream lifetime. |
| CLI and JSON-RPC | Tests inspect multipart fields, select media types, generate a custom file input name, and return companion source. Generation handles file metadata and source only. |

The full .NET build passed with zero warnings and zero errors. All 145 .NET tests passed, including the live transfer and compatibility regressions.

TypeScript compilation and ESLint passed. The extension suite reported 23 passed and zero failed. One opt-in public HTTPS test was skipped because no test URL was supplied. The local RPC, SampleApi, and transfer preview option tests passed.

The Windows x64 archive verifier confirmed the three transfer templates and the self-contained server. Both locked npm installs reported zero vulnerabilities. The package is `artifacts/vsix/api-emmet-0.1.0-win32-x64.vsix` (39,633,620 bytes). Its SHA-256 is `376f10310248da545e7797e6f4c8ee52d960f0e99f1c480c9371673cd5cd9d5a`.

## Native editor and installation

- The existing trusted and compatibility Development Host smoke tests passed.
- An isolated Windows x64 VSIX installation exercised the native response media, owned-download, and metadata pickers against the live SampleApi transfer document. The bundled backend returned streaming source with its companion file.
- The installed server rejected a credential-bearing media declaration and masked the synthetic marker in inspection output. Restricted Mode kept the backend stopped. Uninstall and process cleanup passed.
- These were automated native editor checks. Physical keyboard and mouse interactions were outside the run.

## Measurement method

The live test samples the test process's working set at approximately 10 ms intervals while it uploads 8 MiB and downloads 32 MiB over localhost. The source generates a repeating byte pattern and cannot seek. The destination hashes each chunk instead of retaining the file. SHA-256 and byte counts are compared with independently calculated expectations. Working-set observations include .NET, HTTP, and test overhead and do not measure the server's memory or guarantee a peak between samples.

The complete-suite run recorded 200,052,736 bytes before transfer, 201,641,984 bytes at the observed peak, and 201,641,984 bytes after transfer. The observed increase was 1,589,248 bytes. Both byte-count and SHA-256 comparisons passed.

## Remaining limits

- Transfer generation supports the concrete types listed in the [media type guide](media-type-support.md). XML, unsupported nested multipart structures, arbitrary binary types, and incompatible successful response contracts produce diagnostics.
- Text replies buffer up to 1 MiB. Binary requests and responses stream. Destination-mode callers handle any bytes written before a failure or cancellation. Filesystem policy, output limits and validation belong to the application.
- Redirect policy for an externally configured client remains with its owning application. The built-in credential-provider transport disables redirects and keeps normal TLS validation.
