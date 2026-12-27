# Generate authenticated C# requests

The default examples target .NET 10. See [generation profiles](template-packs.md) for .NET Framework 4.7.2 mappings, authentication delegates, serialization and cancellation differences.

API Emmet reads effective security requirements from a specification. The generated application supplies credentials at runtime. The CLI, server, and VS Code accept strategy and alternative selections through their generation options.

## Select a strategy

| Strategy | Generated contract |
| --- | --- |
| `RequestCallback` | The existing default. The method accepts a callback that can configure each `HttpRequestMessage`. The callback is optional when the specification allows anonymous access. |
| `HttpClientHandler` | The method accepts an application-configured `HttpClient`. Credential handling and transport policy belong to that client or its handler pipeline. |
| `CredentialProvider` | The method accepts an HTTPS base URI and an asynchronous provider. It applies the selected security requirement to the individual request using a redirect-disabled transport. |

Inspect an operation before selecting an alternative. Each row is an OR choice. Within a row, every scheme is required. An empty row permits anonymous requests. Provider mode uses a sole alternative automatically. If there are several, select its zero-based index, including when choosing an explicit anonymous row. When there is no effective security, generation uses the normal `HttpClient` signature.

~~~powershell
$spec = 'tests/ApiEmmet.UnitTests/Fixtures/Authentication.yaml'
dotnet run --project src/ApiEmmet.Cli -- security --spec $spec
dotnet run --project src/ApiEmmet.Cli -- inspect --spec $spec POST Publish
dotnet run --project src/ApiEmmet.Cli -- expand --spec $spec api:GET:Inherited --auth CredentialProvider
dotnet run --project src/ApiEmmet.Cli -- expand --spec $spec api:POST:Publish --auth CredentialProvider --auth-alternative 0 --omit-optional-headers --with-dtos
dotnet run --project src/ApiEmmet.Cli -- expand --spec $spec api:POST:Publish --auth HttpClientHandler --with-dtos
~~~

The same strategy options apply to method-only and method-with-DTO expansion. With `csharp-inline`, put the generated input variables in scope before inserting the snippet. Use `--credential-provider` to set the C# parameter name.

## Supply credentials in the generated application

The delegate takes the target base address, scheme ID, scopes or roles, and a cancellation token. Return `Value` for API keys and bearer/access tokens. For Basic, return the username as `Value` and supply `Password`. Returning a missing credential fails before the request is sent. The delegate uses BCL types and is shared across generated methods without a generated interface declaration.

~~~csharp
using CredentialProvider = System.Func<
    System.Uri, string, System.Collections.Generic.IReadOnlyList<string>,
    System.Threading.CancellationToken,
    System.Threading.Tasks.ValueTask<(string? Value, string? Password)>>;

CredentialProvider provider = async (target, scheme, scopes, cancellationToken) =>
{
    credentials.CheckOrigin(target);
    return scheme switch
    {
        "headerKey" or "queryKey" or "cookieKey" or "secondCookie" =>
            (await credentials.GetApiKeyAsync(scheme, cancellationToken), null),
        "bearer" => (await credentials.GetSessionTokenAsync(cancellationToken), null),
        "oauth" or "oidc" => (await credentials.GetAccessTokenAsync(scheme, scopes, cancellationToken), null),
        "basic" => await credentials.GetBasicCredentialAsync(cancellationToken),
        _ => (null, null)
    };
};
~~~

`credentials` represents an application service. Its implementation can read environment variables, protected configuration, an existing authentication service, or a credential store such as Azure Key Vault. For dependency injection, register the same delegate against an application-controlled service, then inject it into the caller of a generated method.

~~~csharp
services.AddScoped<CredentialProvider>(provider =>
    provider.GetRequiredService<IRegistryCredentials>().GetAsync);
~~~

A bearer token can be opaque. A JWT is one possible bearer token format. An AND alternative for a JWT bearer scheme and a header API key invokes the same delegate once for each scheme and attaches both credentials to the request. Select the corresponding alternative in `inspect` or the VS Code preview picker. OAuth and OpenID Connect use access tokens already supplied by the application and pass the operation's declared scopes to the delegate.

For externally managed authentication, configure the handler before passing the client into the generated method. This setup keeps redirects disabled and leaves the handler in charge of per-request credentials.

~~~csharp
services.AddHttpClient<IRegistryApi, RegistryApi>(client =>
    client.BaseAddress = new Uri("https://registry.example.invalid/api/"))
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    })
    .AddHttpMessageHandler<RegistryAuthenticationHandler>();
~~~

## Credential and transport boundaries

- Provider mode requires an absolute HTTPS base address ending in `/`. It uses an isolated client per invocation, disables redirects, automatic cookies, and proxies, and attaches credentials to the request. A redirect becomes a failed response with the status code. Handler mode gives the application control over pooling, proxies, certificates, and the equivalent redirect policy.
- The application's provider receives the base address so it can scope credentials to an approved origin. A callback or external handler is responsible for keeping credentials out of shared defaults and for preventing credential forwarding outside that origin.
- Query API keys are percent-encoded. Query strings can still appear in server logs, monitoring, or intermediaries. Configure those systems to redact query credentials. Cookie API keys use explicit request cookies and the server must interpret percent escapes for characters outside the safe wire representation.
- Provider failures and authenticated transport failures return generic exceptions. Keep credentials out of application logs, configuration committed to source control, OpenAPI descriptions, and network diagnostics.

[Header parameters](header-parameters.md) · [Scheme support](security-scheme-support.md) · [Microsoft redirect behavior](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.socketshttphandler.allowautoredirect?view=net-10.0)
