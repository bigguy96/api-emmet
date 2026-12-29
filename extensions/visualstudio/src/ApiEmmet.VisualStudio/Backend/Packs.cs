using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace ApiEmmet.VisualStudio.Backend;

// Deny deletion on ancestors and deny writes to approved files for each RPC.
internal sealed class PackLease : IDisposable
{
    private readonly Stack<LocalFile> pins=new();
    internal string Stamp { get; private set; }="";
    internal string RootId { get; private set; }="";

    internal static PackLease Open(string root,CancellationToken token)
    {
        var lease=new PackLease();
        int count=0;
        void Visit(string path,int depth)
        {
            if (depth>12) throw new InvalidDataException();
            var folder=LocalFile.DirectoryLease(path);
            lease.pins.Push(folder);
            if (depth==0) lease.RootId=folder.Identity;
            foreach(var item in Directory.EnumerateFileSystemEntries(path).Take(100).OrderBy(x=>x,StringComparer.Ordinal))
            {
                token.ThrowIfCancellationRequested();
                if (++count>96) throw new InvalidDataException();
                if ((File.GetAttributes(item)&FileAttributes.Directory)!=0) { Visit(item,depth+1); continue; }
                if (item!=Path.Combine(root,"manifest.json") && !item.EndsWith(".sbn",StringComparison.Ordinal))
                    throw new ChoiceRequired("Choose a dedicated pack containing only manifest.json and .sbn files.");
                var file=LocalFile.TemplateLease(item);
                lease.pins.Push(file);
                using var hash=SHA256.Create();
                using var input=File.OpenRead(item);
                lease.Stamp+=item+"\0"+file.Identity+Convert.ToBase64String(hash.ComputeHash(input))+"\0";
            }
        }
        try { Visit(root,0); return lease; }
        catch { lease.Dispose(); throw; }
    }

    public void Dispose() { while(pins.Count>0) pins.Pop().Dispose(); }
}

internal sealed class PackGrant
{
    internal readonly string Root,RootId,Stamp,Id;
    internal readonly JObject Manifest;
    internal readonly Catalog Owner;
    internal readonly long Version;
    internal PackGrant(Catalog owner,long version,string root,PackLease lease,JObject manifest)
    {
        Owner=owner; Version=version; Root=root; RootId=lease.RootId; Stamp=lease.Stamp;
        Manifest=manifest; Id=(string)manifest["id"]!;
    }
    internal PackLease Pin(CancellationToken token)
    {
        var lease=PackLease.Open(Root,token);
        if (lease.RootId==RootId && lease.Stamp==Stamp) return lease;
        lease.Dispose();
        throw new ChoiceRequired("Template files changed. Validate and load the pack again.");
    }
}

internal sealed partial class Catalog
{
    private volatile PackGrant? pack;
    internal PackGrant? Pack => pack;

    internal async Task<PackGrant> ValidatePackAsync(string root,bool confirmed,long version,CancellationToken token)
    {
        if (!confirmed) throw new UnauthorizedAccessException();
        Check(version);
        using var scope=CancellationTokenSource.CreateLinkedTokenSource(token,Lifetime);
        using var lease=await Task.Run(()=>PackLease.Open(root,scope.Token),scope.Token).ConfigureAwait(false);
        var current=pack;
        bool reload=current?.Root==root;
        if (reload && current!.RootId!=lease.RootId) throw new ChoiceRequired("Directory replaced. Unload and authorize again.");
        Check(version);
        var result=await rpc.CallAsync(reload?"template/reload":"template/validate",
            new JObject { ["directories"]=new JArray(root) },scope.Token).ConfigureAwait(false);
        Check(version);
        if (result["diagnostics"]!.Any())
            throw new ChoiceRequired("Pack rejected. Check manifest, duplicate ID, supported capabilities, syntax and include limits.");
        var manifest=(JObject?)result["packs"]!.SingleOrDefault(p=>string.Equals((string?)p["directory"],root,
            StringComparison.OrdinalIgnoreCase))?["manifest"] ?? throw new InvalidDataException();
        return new PackGrant(this,version,root,lease,manifest);
    }

    internal async Task SetPackAsync(PackGrant? next,long version,CancellationToken token)
    {
        if (next!=null && (next.Owner!=this || next.Version!=version)) throw new UnauthorizedAccessException();
        using var lease=next==null ? null : await Task.Run(()=>next.Pin(token),token).ConfigureAwait(false);
        lock(sources)
        {
            Check(version);
            token.ThrowIfCancellationRequested();
            pack=next;
            ++revision;
        }
    }

    internal async Task<PackLease?> PinPackAsync(long version,CancellationToken token)
    {
        Check(version);
        var current=pack;
        if (current==null) return null;
        return await Task.Run(()=>current.Pin(token),token).ConfigureAwait(false);
    }

    private async Task<JToken> RenderAsync(string method,JObject args,long version,CancellationToken token)
    {
        Check(version);
        var current=pack;
        if (current==null) return await ReadAsync(method,args,version,token).ConfigureAwait(false);
        using var lease=await PinPackAsync(version,token).ConfigureAwait(false);
        Check(version);
        foreach(var selection in args.SelectTokens("$..selection").OfType<JObject>())
        {
            if (!current.Manifest["profiles"]!.Values<string>().Contains((string)selection["profile"]!))
                throw new ChoiceRequired("Pack does not support this profile. Change profile or return to built-ins.");
            selection["pack"]=current.Id;
            selection["directories"]=new JArray(current.Root);
        }
        try { return await ReadCoreAsync(method,args,version,token).ConfigureAwait(false); }
        catch(RpcError) { throw new ChoiceRequired("Custom generation failed. Check pack modes, capabilities and selected operation."); }
    }
}
