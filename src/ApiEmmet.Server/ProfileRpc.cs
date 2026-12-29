using ApiEmmet.Core.Generation;
using StreamJsonRpc;

namespace ApiEmmet.Server;

internal sealed record PackRequest(string[]? Directories = null);
internal sealed record ScaffoldRequest(string Id, string? Profile = null, string? DisplayName = null, string? Mode = null);
internal sealed record ProjectRequest(string[] Projects);

internal sealed partial class ServerRpc
{
    [JsonRpcMethod("profile/list")]
    public IReadOnlyList<GenerationProfile> Profiles(CancellationToken token)
    {
        RequireReady(token);
        return GenerationProfiles.All;
    }

    [JsonRpcMethod("profile/detect", UseSingleObjectParameterDeserialization = true)]
    public Detection Detect(ProjectRequest request, CancellationToken token)
    {
        RequireReady(token);
        if (request?.Projects is not { Length: > 0 and <= 32 } || request.Projects.Any(string.IsNullOrWhiteSpace))
            throw RpcErrors.Invalid("Supply 1 to 32 project XML strings.");
        return GenerationProfiles.Detect(request.Projects);
    }

    [JsonRpcMethod("template/packs", UseSingleObjectParameterDeserialization = true)]
    public Task<PackCatalog> Packs(PackRequest? request, CancellationToken token)
    {
        RequireReady(token);
        return TemplatePacks.DiscoverAsync(request?.Directories, token);
    }

    [JsonRpcMethod("template/validate", UseSingleObjectParameterDeserialization = true)]
    public Task<PackCatalog> ValidatePacks(PackRequest? request, CancellationToken token) => Packs(request, token);

    [JsonRpcMethod("template/reload", UseSingleObjectParameterDeserialization = true)]
    public Task<PackCatalog> ReloadPacks(PackRequest? request, CancellationToken token)
    {
        RequireReady(token);
        return TemplatePacks.ReloadAsync(request?.Directories, token);
    }

    [JsonRpcMethod("template/preview", UseSingleObjectParameterDeserialization = true)]
    public Task<AbbreviationExpandResponse> Preview(AbbreviationRequest? request, CancellationToken token) =>
        ExpandAbbreviation(request, token);

    [JsonRpcMethod("template/scaffold", UseSingleObjectParameterDeserialization = true)]
    public async Task<Dictionary<string, string>> Scaffold(ScaffoldRequest request, CancellationToken token)
    {
        RequireReady(token);
        if (request == null) throw RpcErrors.Invalid("Supply a pack identifier.");
        try { return await TemplatePacks.ScaffoldAsync(request.Id, request.Profile, token, request.DisplayName, request.Mode); }
        catch (ArgumentException e) { throw RpcErrors.Invalid(e.Message); }
    }
}
