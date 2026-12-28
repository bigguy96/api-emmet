using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ApiEmmet.VisualStudio.Backend;
using Xunit;

namespace ApiEmmet.VisualStudio.Tests;

public sealed class GenerationTests
{
    private static readonly string Root=Path.Combine(AppContext.BaseDirectory,"ConsumerEvidence");

    [Fact]
    public async Task ProfilesAndStandaloneConsumers()
    {
        using var session=new Session();
        var c=await CatalogTests.Start(session);
        await c.LoadAsync("dispatch",CatalogTests.Fixture(),true,default);
        await c.LoadAsync("sample",Path.Combine(AppContext.BaseDirectory,"Fixtures","SampleApi.openapi.json"),true,default);
        var version=c.Revision;
        foreach (var profile in await c.ProfilesAsync(version,default))
        {
            async Task Save(string name,string text,bool dependencies=false,bool json=false)
            {
                var p=await c.GenerateAsync(text,profile,null,dependencies,version,default,json);
                Assert.False(p.Incomplete,p.Metadata);
                Assert.NotEmpty(p.Files);
                var folder=Path.Combine(Root,profile["id"]!.ToString(),name);
                Directory.CreateDirectory(folder);
                for(int i=0;i<p.Files.Count;i++)
                    File.WriteAllText(Path.Combine(folder,i+".cs"),p.Files[i].Code);
                if (name=="dependencies") Assert.True(p.Files.Count>1);
                if (profile["id"]!.ToString()=="csharp-net472") Assert.Contains("Newtonsoft.Json",p.Metadata);
            }
            await Save("get","api:dispatch:get:fetch_dispatch:csharp-service:with-dtos");
            await Save("post","api:dispatch:post:stage-dispatch:csharp-service:with-dtos");
            await Save("locations","api:sample:get:GetLocations:csharp-service:with-dtos",json:true);
            await Save("put","api:sample:put:ChangeSubscriptionLocation:csharp-service:with-dtos",json:true);
            await Save("delete","api:sample:delete:DeleteSubscription:csharp-service:with-dtos",json:true);
            await Save("dto","api:dispatch:dto:DispatchRecord:model");
            await Save("dependencies","api:dispatch:get:fetch_dispatch:csharp-service",true);
            var single=await c.GenerateAsync("api:get:fetch_dispatch",profile,"csharp-inline",false,version,default);
            Assert.Contains("csharp-inline",single.Metadata);
            await Assert.ThrowsAsync<ChoiceRequired>(()=>c.GenerateAsync("api:get:no_such_operation",profile,null,false,version,default));
        }
    }

    [Fact]
    public async Task RecursionAndTransferBoundaries()
    {
        using var session=new Session();
        var c=await CatalogTests.Start(session);
        await c.LoadAsync("tree",CatalogTests.Fixture("archive.yaml"),true,default);
        await c.LoadAsync("scan",CatalogTests.Fixture("imaging.yaml"),true,default);
        var profile=(await c.ProfilesAsync(c.Revision,default))[0];
        var tree=await c.GenerateAsync("api:tree:dto:FolderNode:model",profile,null,false,c.Revision,default);
        Assert.False(tree.Incomplete);
        Assert.True(tree.Files.Count>=2);
        var chain=await c.GenerateAsync("api:tree:dto:FolderChain:model",profile,null,false,c.Revision,default);
        Assert.True(chain.Incomplete);
        Assert.False(chain.Insertable);
        await Assert.ThrowsAsync<ChoiceRequired>(()=>c.GenerateAsync("api:scan:get:download_scan:csharp-service",
            profile,null,false,c.Revision,default));
    }

    [Fact]
    public async Task TimingsAndAmbiguity()
    {
        using var session=new Session();
        var c=await CatalogTests.Start(session);
        Directory.CreateDirectory(Root);
        var profile=(await c.ProfilesAsync(0,default))[0];
        using var log=new StreamWriter(Path.Combine(Root,"measurements.txt"));
        foreach(var alias in new[]{"small","large"})
        {
            var file=CatalogTests.Fixture();
            if (alias=="large")
            {
                var doc=Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(file));
                var paths=doc["paths"]!;
                for(int i=0;i<1000;i++)
                {
                    var path=paths["/dispatches/{tracking_id}"]!.DeepClone();
                    path["get"]!["operationId"]="getParcel"+i;
                    paths["/p"+i+"/{tracking_id}"]=path;
                }
                file=Path.Combine(Root,"large.json");
                File.WriteAllText(file,doc.ToString());
            }
            log.WriteLine(alias+" bytes "+new FileInfo(file).Length);
            var watch=Stopwatch.StartNew();
            void Mark(string label) { log.WriteLine(label+" "+watch.Elapsed.TotalMilliseconds.ToString("F2")); watch.Restart(); }
            await c.LoadAsync(alias,file,true,default);
            Mark("load");
            long v=c.Revision;
            var page=await c.PageAsync(false,alias,"fetch_dispatch","",0,v,default);
            Mark("endpoint");
            await c.PageAsync(true,alias,"Dispatch","",0,v,default);
            Mark("schema");
            await c.InspectAsync(page.Rows[0],v,default);
            Mark("inspect");
            await c.GenerateAsync($"api:{alias}:get:fetch_dispatch:csharp-service",profile,null,false,v,default);
            Mark("expand");
            await c.GenerateAsync($"api:{alias}:dto:DispatchRecord:model",profile,null,false,v,default);
            Mark("dto");
            if(alias=="large") Assert.Equal(20,(await c.PageAsync(false,alias,"","",20,v,default)).Rows.Length);
        }
        await Assert.ThrowsAsync<ChoiceRequired>(()=>c.GenerateAsync("api:get:fetch_dispatch",profile,null,false,c.Revision,default));
    }
}
