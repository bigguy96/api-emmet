# Media type selection and transfer support

The default examples target .NET 10. See [generation profiles](template-packs.md) for .NET Framework 4.7.2 mappings, authentication delegates, serialization and cancellation differences.

| Declared type | Request | Successful response |
| --- | --- | --- |
| `application/json`, `application/*+json`, `text/json` | Existing JSON bodies and DTOs | Existing JSON deserialization and DTOs |
| `text/plain` | UTF-8 string | Text string, buffered up to 1 MiB |
| `multipart/form-data` | Streamed file parts, scalar fields, repeated scalar or file parts, and single JSON parts | Diagnostic |
| `application/x-www-form-urlencoded` | Scalar fields and scalar arrays | Diagnostic |
| `application/octet-stream`, `application/pdf`, `application/zip` | Streamed request body | Streamed download |
| `image/png`, `image/jpeg`, `image/gif`, `image/webp`, `image/tiff`, `image/bmp` | Streamed request body | Streamed download |

The resolver accepts concrete media declarations. XML, wildcards, credential-bearing media parameters, arbitrary media types, nested multipart encodings, custom part headers, and URL-encoded objects produce diagnostics. File arrays use repeated form names. Supported multipart `encoding.contentType` sets the part MIME type. URL-encoded scalar arrays support repeated form keys and an explicitly non-exploded form array.

OpenAPI 3.0 commonly uses `type: string, format: binary` for raw data. OpenAPI 3.1 can describe raw data using a concrete media type with an empty schema or using `contentMediaType` without text encoding. JSON `format: byte` and `contentEncoding: base64` represent encoded strings rather than file streams. Other string formats retain their ordinary mappings. [OpenAPI binary data](https://spec.openapis.org/oas/v3.1.1.html#working-with-binary-data)

JSON-only alternatives keep existing preference rules. Several supported representations with different C# contracts require explicit selection. Multiple binary success types share a streaming contract. Choose a concrete request type for uploads when the operation offers several request types. A selected response type must be present in each declared successful response with a body. A supported binary or text response is checked against its declared media type before transfer. Different successful JSON schema types still produce a diagnostic.

Use `--request-media` and `--response-media` in the CLI, the media pickers in VS Code, or `generationOptions.requestMediaType` and `responseMediaType` in JSON-RPC. The same projection serves standalone templates and method-with-DTO generation. DTO dependency generation includes JSON parts and ordinary JSON payloads. A raw binary envelope or multipart file field has no JSON DTO.

[Uploads](file-uploads.md) · [Downloads](file-downloads.md) · [JSON-RPC](json-rpc-protocol.md)
