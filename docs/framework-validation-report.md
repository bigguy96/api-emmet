# Framework validation · 2026-12-27

Compilation uses separate reference sets. Runtime evidence comes from generated code executed in tests and the checked-in [modern](../samples/SampleConsumer) and [legacy](../samples/LegacyConsumer) consumers. Neither application depends on Core or the server.

| Check | csharp-net10 | csharp-net472 |
| --- | --- | --- |
| Target compilation | Passed with .NET 10 reference assemblies, nullable enabled | Passed with Roslyn C# 7.3, Microsoft.NETFramework.ReferenceAssemblies.net472 1.0.3 and Newtonsoft.Json 13.0.4 net45 |
| Sample verbs, paths, queries and headers | Live v1, 27 operations, both templates | Captured v1, 27 combined services |
| Multipart, raw body, text, streamed response, media choice | 11 transfer operations and snippets | 11 transfer operations and snippets |
| [Unrelated fixtures](api-compatibility-report.md) | 12/13 standalone with supplied types | 10/13 with generated types |
| JSON runtime | System.Text.Json DTO round trips, requiredness, nulls, references and enums | Json.NET multipart metadata and response in Windows consumer. Full serializer parity untested |
| Authentication runtime | Controlled handlers cover schemes and cancellation. Live sample with synthetic credentials | Live sample authenticated GET with custom header |
| Failure and cancellation | Handler errors, partial copies, provider and stream cancellation tested | Compiled paths. Equivalent runtime failure matrix untested |

GET, POST, PUT, PATCH and DELETE generation is covered across the sample contracts. The independent counts have different model requirements. Typed unions and a direct recursive collection remain unsupported. The earlier legacy identifier collision failed actual target compilation before [D1](defect-register.md).

## Windows comparison

Run the [consumer instructions](template-packs.md#run-the-consumers) against the same loopback SampleApi. Both clients completed UploadMetadata and DownloadSecure. Both reported the following SHA-256 results and preserved the caller's upload stream.

| Transfer | Bytes | Digest |
| --- | ---: | --- |
| Upload | 3 | 039058C6F2C0CB492C533B0A4D14EF77CC0F78ABCCCED5287D84A1A2011CFB81 |
| Download | 41 | 5BBC095292D8673A59CF3210F465B88954545F806413B7EFF4D186D3705B9E76 |

This compares observable results on Windows 11 with an installed compatible .NET Framework runtime (release key 534296). Exact 4.7.2 runtime execution and byte-for-byte header equality were not tested. Modern integration also streams 8 MiB in and 32 MiB out with hash verification.

Legacy date and time fields use strings, untyped JSON uses JToken and credentials use Task. Reference annotations are unavailable. Json.NET conversion is synchronous and buffered. Cancellation may wait on framework reads lacking token overloads. Modern clients use DateOnly, TimeOnly, JsonElement and ValueTask where applicable. See [profile details](template-packs.md) for null handling, enum converters and caller responsibilities.
