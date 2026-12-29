using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace ApiEmmet.VisualStudio.Backend;

internal sealed partial class Catalog
{
    private sealed class Source
    {
        internal string Path = "", Identity = "";
        internal JObject Response = null!;
        internal DateTime? Reloaded;
        internal bool Failed;
        internal string? Url;
    }

    private readonly Dictionary<string,Source> sources = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim changes = new(1), reads = new(4);
    private readonly RpcClient rpc;
    private readonly Action retire;
    private long revision;
    private bool changing;
    internal long Epoch { get; }
    internal CancellationToken Lifetime { get; }
    internal long Revision { get { lock (sources) return revision; } }
    internal string[] Aliases { get { lock (sources) return sources.Keys.ToArray(); } }
    internal bool Supports(string capability) => (bool?)rpc.Capabilities?[capability] == true;
    internal int Count { get { lock (sources) return sources.Count; } }

    internal Catalog(RpcClient rpc,long epoch,CancellationToken lifetime,Action retire)
    {
        this.rpc=rpc;
        this.retire=retire;
        Epoch=epoch;
        Lifetime=lifetime;
    }

    internal void Check(long version)
    {
        Lifetime.ThrowIfCancellationRequested();
        lock (sources)
            if (version != revision || changing) throw new OperationCanceledException();
    }

    internal JObject[] Summaries()
    {
        lock (sources) return sources.Values.Select(s => new JObject
        {
            ["api"]=s.Response["api"], ["diagnostics"]=s.Response["diagnostics"],
            ["status"]=s.Failed ? "Reload failed. Previous revision retained." : "Loaded",
            ["lastSuccessfulReload"]=s.Reloaded?.ToString("u")
        }).ToArray();
    }

    // Only the explicit picker/confirmation path calls this method. A grant cannot
    // cross the catalog boundary or be reconstructed from solution settings.
    internal Task LoadAsync(string alias,string file,bool confirmed,CancellationToken token)
    {
        Lifetime.ThrowIfCancellationRequested();
        if (!System.Text.RegularExpressions.Regex.IsMatch(alias, @"\A[A-Za-z0-9_.-]{1,64}\z")) throw new ArgumentException();
        if (!confirmed) throw new UnauthorizedAccessException();
        return ChangeAsync("api/load",alias,file,token);
    }

    internal Task ReloadAsync(string alias,CancellationToken token) => ChangeAsync("api/reload",alias,null,token);
    internal Task UnloadAsync(string alias,CancellationToken token) => ChangeAsync("api/unload",alias,null,token);

    internal static string NormalizeHttps(string value)
    {
        if (value.Length>2048 || value.Any(c=>c<'!' || c>'~') || value.IndexOfAny(new[]{'@','?','#','\\'})>=0 ||
            !Uri.TryCreate(value,UriKind.Absolute,out var uri) || uri.Scheme!=Uri.UriSchemeHttps ||
            !uri.IsWellFormedOriginalString() || uri.UserInfo.Length!=0 || uri.Host.Length==0)
            throw new ChoiceRequired("Use an absolute HTTPS URL without credentials, query or fragment.");
        return uri.AbsoluteUri;
    }

    internal string? Remote(string alias)
    {
        lock(sources) return sources.TryGetValue(alias,out var source)?source.Url:null;
    }

    internal Task RemoteAsync(string alias,string url,bool reload,bool confirmed,CancellationToken token)
    {
        if (!confirmed || !Supports("remoteLoading") || NormalizeHttps(url)!=url) throw new UnauthorizedAccessException();
        if (!System.Text.RegularExpressions.Regex.IsMatch(alias, @"\A[A-Za-z0-9_.-]{1,64}\z")) throw new ArgumentException();
        return ChangeAsync(reload?"api/reload":"api/load",alias,null,token,url);
    }

    private async Task ChangeAsync(string method,string alias,string? file,CancellationToken cancel,string? url=null)
    {
        Lifetime.ThrowIfCancellationRequested();
        using var scope = CancellationTokenSource.CreateLinkedTokenSource(cancel,Lifetime);
        var token=scope.Token;
        await changes.WaitAsync(token).ConfigureAwait(false);
        Source? source=null;
        try
        {
            token.ThrowIfCancellationRequested();
            lock (sources)
            {
                sources.TryGetValue(alias,out source);
                if ((method=="api/load") == (source!=null))
                    throw new RpcError(-32000,new JObject { ["code"]=source==null ? "apiNotFound" : "aliasInUse" });
                if (method=="api/reload" && url!=source!.Url) throw new UnauthorizedAccessException();
                changing=true;
                ++revision;
            }
            var request=new JObject { ["alias"]=alias };
            if (file != null) request["path"]=file;
            if (url!=null && method=="api/load") request["url"]=url;
            var max = Math.Min(16*1024*1024,rpc.Capabilities!.Value<long>("maxSpecificationBytes"));
            // Path and handle operations can block on local filesystem filters.
            using var lease = method=="api/unload" || url!=null ? null : await Task.Run(() =>
                LocalFile.Open(file ?? source!.Path,max,source?.Identity),token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            try
            {
                var result=(JObject)await rpc.CallAsync(method,request,token,timeoutMs:30000).ConfigureAwait(false);
                lock (sources)
                {
                    Lifetime.ThrowIfCancellationRequested();
                    if (method=="api/unload")
                    {
                        if (!StringComparer.OrdinalIgnoreCase.Equals(alias,(string?)result["alias"])) throw new InvalidDataException();
                        sources.Remove(alias);
                    }
                    else
                    {
                        var api=result["api"]!;
                        if (!StringComparer.OrdinalIgnoreCase.Equals(alias,(string?)api["alias"]) ||
                            api["revision"]?.Type!=JTokenType.Integer) throw new InvalidDataException();
                        sources[alias]=new Source { Path=file ?? source?.Path ?? "", Identity=lease?.Identity ?? "", Url=url, Response=result,
                            Reloaded=method=="api/reload" ? DateTime.UtcNow : (DateTime?)null };
                    }
                }
            }
            catch (RpcError e) when (e.Code == -32000 || e.Code == -32602) { throw; }
            catch
            {
                // No authoritative reply. Close only this job and discard its entire catalog.
                retire();
                throw;
            }
        }
        catch
        {
            if (method=="api/reload" && source != null) lock (sources) source.Failed=true;
            throw;
        }
        finally
        {
            lock (sources) changing=false;
            changes.Release();
        }
    }

    internal async Task<JToken> ReadAsync(string method,JObject? args,long version,CancellationToken cancel)
    {
        Lifetime.ThrowIfCancellationRequested();
        switch (method)
        {
            case "endpoint/list": case "endpoint/search": case "endpoint/inspect":
            case "profile/list": case "template/list": case "api/list":
            case "template/packs": case "template/scaffold":
            case "abbreviation/suggest": case "abbreviation/validate": case "abbreviation/expand": break;
            case "schema/list": case "schema/search": case "schema/inspect":
            case "schema/generate": case "schema/generateDependencies": case "schema/generateSelected": case "schema/generateAll":
                if (!Supports("dtoGeneration")) throw new NotSupportedException();
                break;
            default: throw new UnauthorizedAccessException();
        }
        if (args != null && args.Descendants().OfType<JProperty>().Any(p =>
            p.Name.Equals("directories",StringComparison.OrdinalIgnoreCase) ||
            p.Name.Equals("pack",StringComparison.OrdinalIgnoreCase))) throw new UnauthorizedAccessException();
        return await ReadCoreAsync(method,args,version,cancel).ConfigureAwait(false);
    }

    private async Task<JToken> ReadCoreAsync(string method,JObject? args,long version,CancellationToken cancel)
    {
        using var scope=CancellationTokenSource.CreateLinkedTokenSource(cancel,Lifetime);
        await reads.WaitAsync(scope.Token).ConfigureAwait(false);
        try
        {
            Check(version);
            var result=await rpc.CallAsync(method,args,scope.Token).ConfigureAwait(false);
            Check(version);
            scope.Token.ThrowIfCancellationRequested();
            return result;
        }
        finally { reads.Release(); }
    }
}
