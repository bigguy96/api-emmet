# OpenAPI to C# DTO type mapping

The default examples target .NET 10. See [generation profiles](template-packs.md) for .NET Framework 4.7.2 mappings, authentication delegates, serialization and cancellation differences.

Both automatic DTOs and generated request and response signatures use Core's C# type mapper. Method-only generation keeps its original projection so callers can continue supplying their own types.

| OpenAPI shape | Generated C# |
| --- | --- |
| `string`, `boolean` | `string`, `bool` |
| `integer`, `int32`, `int64` | `int` by default, `long` for `int64` |
| `number`, `float`, `double`, `decimal` | `double` by default, `float` for `float`, `decimal` for explicit `decimal` |
| `date`, `date-time` | `DateOnly` for a calendar date, `DateTimeOffset` for an instant with offset |
| `time`, `duration`, `uuid` | `TimeOnly`, `TimeSpan`, `Guid` |
| `string` with `byte` | `byte[]` serialized as a base64 JSON string |
| JSON string with `contentEncoding: base64` | `byte[]` serialized as a base64 JSON string |
| Raw binary representation | A streaming method argument, multipart upload type, or download result, according to the media type and operation. It has no JSON DTO. |
| `array` | `T[]` by default or `List<T>`, with the item schema mapped independently |
| Dictionary-only object with typed `additionalProperties` | `Dictionary<string, T>` |
| Open object with named properties | C# class with optional `JsonExtensionData` for untyped extra values |
| Unconstrained or free-form inline value | `JsonElement` |
| Homogeneous string or signed 64-bit integer enum | C# enum with a converter for exact JSON values, including case and punctuation |

Presence and nullability are modeled independently. A property listed in `required` uses the C# `required` modifier. OpenAPI 3.0 `nullable` or an OpenAPI 3.1 type union with `null` determines the required property's `?` annotation. Optional properties use nullable C# storage. For an optional property whose schema excludes null, default serialization omits a null value. An optional property whose schema allows null can serialize as null. The generated type cannot distinguish an omitted optional value from an explicit JSON null. Track that distinction in a hand-written wrapper where needed.

Combined methods preserve the default .NET HTTP JSON number handling and use case-sensitive matching for exact JSON member names. Non-nullable DTO reference annotations are respected by the generated method's serializer. A separate caller using DTOs directly controls its serializer settings. `JsonPropertyName` and enum converters preserve wire names and values without using schema defaults or examples.

Named models reserve identifiers in sorted component order. Names and filenames are ASCII, sanitized for C# and Windows, and case-insensitive filename collisions receive numeric suffixes. Anonymous names include a deterministic hash of their schema location. Properties that normalize to the same C# name receive distinct identifiers and retain their original JSON names. Descriptions are emitted as escaped, single-line XML text with credential-like assignments and URI credentials masked by Core's redactor.

References resolve within the loaded document and reuse the resulting declaration. Recursive or mutually recursive class properties are supported. Directly recursive arrays, dictionaries, and aliases require a hand-written type. Compatible open object `allOf` branches merge their properties and required sets. Conflicting properties, cyclic inheritance, closed or typed extra-property constraints inside compositions, and mixed named and typed extra properties receive diagnostics. Nullability-only reference siblings use the existing type narrowing rules. Other constraint-bearing reference siblings receive a diagnostic when they cannot be projected safely.

The generator reports unsupported `oneOf`, `anyOf`, discriminators, unrepresentable unions, and mixed or noninteger numeric enums. DTOs express a serialization shape. Value ranges, regex patterns, format-specific validation, and other advanced JSON Schema keywords require separate validation against the contract.
