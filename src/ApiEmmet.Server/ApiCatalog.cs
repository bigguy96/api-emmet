using ApiEmmet.Core.Abbreviations;

namespace ApiEmmet.Server;

internal sealed record LoadedApi(NamedApiSpecification Document, SpecificationSource Source, long Revision)
{
    public ApiSummary Summary => new(Document.Name, Document.Specification.Title, Document.Specification.Version,
        Source.Kind, Document.Specification.Operations.Count, Revision);
}

internal sealed class CatalogSnapshot(IEnumerable<LoadedApi> entries)
{
    public IReadOnlyList<LoadedApi> Apis { get; } =
        entries.OrderBy(api => api.Document.Name, StringComparer.OrdinalIgnoreCase).ToArray();

    private EndpointResolver? _resolver;

    public EndpointResolver Resolver => LazyInitializer.EnsureInitialized(ref _resolver,
        () => new(Apis.Select(api => api.Document)));

    public LoadedApi? Find(string alias) =>
        Apis.FirstOrDefault(api => api.Document.Name.Equals(alias, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<LoadedApi> Select(string? alias) => alias is null
        ? Apis
        : [Find(alias) ?? throw RpcErrors.Failure("apiNotFound", "That API alias is not loaded.")];
}

internal sealed class ApiCatalog(ServerOptions options, SpecificationLoader loader)
{
    private readonly SemaphoreSlim _changes = new(1, 1);
    private CatalogSnapshot _snapshot = new([]);
    private long _revision;

    public CatalogSnapshot Snapshot => Volatile.Read(ref _snapshot);

    public Task<ApiLoadResponse> LoadAsync(string alias, SpecificationSource source, CancellationToken token) =>
        UpdateAsync(alias, source, token);

    public Task<ApiLoadResponse> ReloadAsync(string alias, CancellationToken token) => UpdateAsync(alias, null, token);

    public async Task<ApiUnloadResponse> UnloadAsync(string alias, CancellationToken token)
    {
        await _changes.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var snapshot = Snapshot;
            var previous = snapshot.Find(alias) ?? throw RpcErrors.Failure("apiNotFound", "That API alias is not loaded.");
            token.ThrowIfCancellationRequested();
            Volatile.Write(ref _snapshot, new CatalogSnapshot(snapshot.Apis.Where(api => api != previous)));
            return new(previous.Document.Name);
        }
        finally
        {
            _changes.Release();
        }
    }

    private async Task<ApiLoadResponse> UpdateAsync(string alias, SpecificationSource? source, CancellationToken token)
    {
        await _changes.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var snapshot = Snapshot;
            var previous = snapshot.Find(alias);
            if (source is null)
            {
                if (previous is null)
                {
                    throw RpcErrors.Failure("apiNotFound", "That API alias is not loaded.");
                }

                alias = previous.Document.Name;
                source = previous.Source;
            }
            else if (previous is not null)
            {
                throw RpcErrors.Failure("aliasInUse", "That alias is already loaded. Use api/reload or api/unload.");
            }
            else if (snapshot.Apis.Count >= options.MaxApis)
            {
                throw RpcErrors.Failure("apiLimitReached", "Unload an API before loading another.");
            }

            var parsed = await loader.LoadAsync(source, token).ConfigureAwait(false);
            var diagnostics = parsed.Diagnostics.Select(ProtocolMetadata.Diagnostic).ToArray();
            if (parsed.Specification is not { } specification)
            {
                throw RpcErrors.Failure("invalidSpecification", "The OpenAPI specification could not be loaded.", diagnostics);
            }

            token.ThrowIfCancellationRequested();
            var updated = new LoadedApi(new(alias, specification), source, ++_revision);
            Volatile.Write(ref _snapshot, new CatalogSnapshot(snapshot.Apis.Where(api => api != previous).Append(updated)));
            return new(updated.Summary, diagnostics);
        }
        finally
        {
            _changes.Release();
        }
    }
}
