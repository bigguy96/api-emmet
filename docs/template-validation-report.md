# Generation profile and template validation

The pre-change solution built with zero warnings and errors. All 145 .NET tests passed. The Node suite passed 23 tests and skipped the opt-in public HTTPS test. The prior [transfer report](file-transfer-validation-report.md), repository history and passing regressions establish media selection, upload and download behavior. The repository does not identify individual prompts 12A, 12B and 12C, so their exact acceptance criteria could not be independently matched.

| Check | Observed result on Windows x64 |
| --- | --- |
| Solution build and tests | Zero warnings and errors, 153 tests passed |
| Modern output | Existing Roslyn, CLI, RPC, SampleApi, authentication, DTO and file transfer regressions passed |
| Legacy compilation | Roslyn C# 7.3 with Microsoft.NETFramework.ReferenceAssemblies.net472 1.0.3 and Newtonsoft.Json 13.0.4 net45. Combined output for the SampleApi capture, live transfer operations, recursive Cargo fixture and authenticated Publish compiled. The transfer suite also compiles legacy inline snippets in method wrappers. |
| Consumer runtime | Both sample programs uploaded 3 bytes of synthetic data with a JSON metadata part and received 41 bytes from the authenticated download. The legacy executable ran on the installed Windows Framework runtime, release key 534296. This does not establish runtime behavior on an original 4.7.2-only installation. |
| Custom packs | Covered scaffold, overwrite refusal, reload, duplicate and reserved IDs, context mismatch, invalid syntax, missing and circular includes, traversal, restricted access, oversized inputs, output amplification and cancellation |
| Editor client | TypeScript and ESLint passed. Node passed 24 tests with one opt-in public HTTPS test skipped. The suite exercises discovery, validation, reload, preview, framework detection and trust over the actual transport. |
| Desktop host | Trusted and Restricted Mode Development Host checks passed. Isolated VSIX installation, bundled backend without dotnet on PATH, trusted expansion including workspace-selected legacy generation with DTOs, restricted startup prevention, uninstall and process cleanup passed. |
| Package | Windows x64 VSIX verified, 336 entries, 39,675,263 bytes, SHA-256 `b2f63c10465250680a96a3455ffd0ddfef97389ce0beb23a5b391079863f011b`. Both manifests and both sets of 12 templates are required by the verifier. |

These results cover the supplied fixtures. No third-party custom pack was certified, and other operating systems and architectures were outside this run. The [authoring guide](template-packs.md) records the remaining trust, detection and serialization limitations.
