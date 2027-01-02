# Generated code rights · assessment

Separate the engine and adapter license, the template source license, output permissions, input rights and dependencies in the consuming project. Running the tool alone need not transfer the tool license to every result. The actual material copied matters. GPL §0 explicitly addresses the output boundary in the [license text](https://opensource.org/license/gpl-3-0).

| Output | What reaches the application |
|---|---|
| DTOs and request/response models | Dto/class.sbn, enum, document and client templates contribute structure and annotations. Specifications supply names, members, types, routes and wire values. Even small outputs need input review. |
| C# methods and service classes | Inline, request and service templates contribute reusable construction, serialization, error and response logic. Both modern and legacy variants include fixed source. |
| Authentication | Request/credentials.sbn contains provider invocation, exceptions and cancellation logic. Generated code can reproduce that expression. No credential grant accompanies it. |
| Transfer helpers | Transfer/support.sbn contains 59 modern and 74 legacy nonempty lines including stream ownership and disposal. These and request/response fragments may carry substantial literal implementation text. |
| Custom packs, starter copies and third-party specs | Check each author's license, restrictions and confidentiality, including copied template source, embedded examples, data models and documentation. A starter pack is editable source, distinct from rendered output. |

Substantial fixed blocks are technically possible and expected in larger outputs. Legal substantiality depends on facts. Until approved, preserve applicable notices and avoid promising unrestricted proprietary use. With MIT or Apache project terms, independently permit use of template-derived output without forcing developers to track boilerplate attribution. Under copyleft seek specific exception review with all contributors. Keep dependencies such as Newtonsoft.Json subject to their own terms. No generated headers or source changes.

Review the [draft permission](drafts/generated-output.md) only after [authority checks](release-ownership-checklist.md). Validate examples from both profiles, generated SDKs, DTO-only files and custom pack mixtures before publishing.
