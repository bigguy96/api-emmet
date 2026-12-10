# Security scheme support

Use `security --spec <file>` or the `security/list` JSON-RPC method for declared schemes. Use `inspect` or `endpoint/inspect` for an operation's effective alternatives, required scopes, and provider diagnostics.

| Scheme | Credential provider behavior |
| --- | --- |
| HTTP Bearer | Apply an externally supplied bearer token to `Authorization`. `bearerFormat` is informational. |
| HTTP Basic | Base64-encode a UTF-8 username and password and apply `Authorization: Basic`. A username may not contain a colon. |
| API key in header | Set a single custom request header after validating its name and value. |
| API key in query | Add an independently percent-encoded parameter name and value. |
| API key in cookie | Put the cookie in the request's single `Cookie` header with percent-encoded value characters. Multiple declared key cookies share that header. |
| OAuth 2.0 | Apply an application-supplied bearer access token. Inspect authorization code, client credentials, implicit, or password flow metadata and declared scope names. |
| OpenID Connect | Apply an application-supplied bearer access token and pass the operation's scopes to the provider. The discovery URL is metadata. |
| Digest, mutual TLS, and other schemes | The provider returns an unsupported-scheme diagnostic. Select `HttpClientHandler` to implement the scheme in the application. |

An operation's security overrides global security. An empty operation-level array disables inheritance. An empty requirement in an alternatives list represents anonymous access. The provider applies every scheme in the chosen requirement object. If two schemes need the same authorization header, or a key conflicts with an explicit header, query parameter or cookie, choose a different alternative or adjust the contract. Header comparisons ignore case. Query and cookie names compare ordinally.

OAuth token and authorization endpoints and OpenID discovery locations are shown as metadata with credentials, queries, and fragments removed. The provider uses a declared OAuth scope set that fits one available flow. Token acquisition, discovery requests, refresh, and storage belong to the generated application's authentication service.

~~~powershell
dotnet run --project src/ApiEmmet.Cli -- inspect --spec tests/ApiEmmet.UnitTests/Fixtures/Authentication.yaml GET Digest
dotnet run --project src/ApiEmmet.Cli -- expand --spec tests/ApiEmmet.UnitTests/Fixtures/Authentication.yaml api:GET:Digest --auth HttpClientHandler
~~~

[OpenAPI Security Requirement Object](https://spec.openapis.org/oas/v3.1.1.html#security-requirement-object) · [Credential providers](authentication.md)
