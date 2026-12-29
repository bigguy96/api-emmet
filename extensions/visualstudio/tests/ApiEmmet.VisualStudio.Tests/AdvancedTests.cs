using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ApiEmmet.VisualStudio.Backend;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ApiEmmet.VisualStudio.Tests;

[Collection("Reviewed output")]
public class AdvancedTests
{
    internal static string Evidence => Path.Combine(AppContext.BaseDirectory,"AdvancedEvidence");
    internal static async Task<string> SaveAsync(Catalog c,JObject profile,string scenario,Preview preview)
    {
        Assert.False(preview.Incomplete,preview.Metadata);
        var path=Directory.CreateDirectory(Path.Combine(Evidence,(string)profile["id"]!,scenario,Guid.NewGuid().ToString("N"))).FullName;
        var plan=await OutputPlan.PrepareAsync(c,c.Revision,OutputTests.Project,path,preview.Files,false,default);
        var report=await plan.ExecuteAsync(true,OutputTests.Read,default);
        foreach(var item in preview.Files)
            Assert.Equal(item.Code,File.ReadAllText(Path.Combine(path,item.Name)));
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(path)!,"latest.txt"),path);
        return report;
    }

    [Fact]
    public async Task ScaffoldReviewAndConsumers()
    {
        using var session=new Session();
        var c=await CatalogTests.Start(session);
        await c.LoadAsync("dispatch",CatalogTests.Fixture(),true,default);
        await c.LoadAsync("smart",Path.Combine(AppContext.BaseDirectory,"Fixtures","Smart.yaml"),true,default);
        foreach(var p in await c.ProfilesAsync(c.Revision,default))
        {
            var folder=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                var files=(JObject)await c.ReadAsync("template/scaffold",new JObject { ["id"]="example",["profile"]=p["id"] },c.Revision,default);
                var scaffold=await OutputPlan.PrepareAsync(c,c.Revision,OutputTests.Project,folder,
                    files.Properties().Select(f=>(f.Name,f.Value.ToString())),true,default);
                Assert.DoesNotContain("Unattempted",await scaffold.ExecuteAsync(true,OutputTests.Read,default));
                Assert.Null(c.Pack);
                foreach(var name in new[]{"Dto/class.sbn","csharp-service.sbn","Dto/client.sbn"})
                    File.AppendAllText(Path.Combine(folder,name),"\n// custom proof\n");
                var grant=await c.ValidatePackAsync(folder,true,c.Revision,default);
                await c.SetPackAsync(grant,c.Revision,default);
                var preview=await c.BatchAsync("dispatch",new[]{"DispatchRecord","CargoAddress"},p,c.Revision,default);
                Assert.Contains(preview.Files,f=>f.Code.Contains("custom proof"));
                await SaveAsync(c,p,"customBatch",preview);
                foreach(var op in new[]{"Both","Upload"})
                {
                    var text="api:smart:"+(op=="Both"?"get":"post")+":"+op+":csharp-service:with-dtos";
                    var form=await c.FormAsync(text,p,null,c.Revision,default);
                    var result=await c.GenerateAsync(text,p,null,false,c.Revision,default,form:form);
                    Assert.Contains(result.Files,f=>f.Code.Contains("custom proof"));
                    await SaveAsync(c,p,"custom"+op,result);
                }
                await c.SetPackAsync(null,c.Revision,default);
                await SaveAsync(c,p,"all",await c.BatchAsync("dispatch",null,p,c.Revision,default));
            }
            finally { Directory.Delete(folder,true); }
        }
    }

    [Fact]
    public async Task Measurements()
    {
        Directory.CreateDirectory(Evidence);
        using var log=new StreamWriter(Path.Combine(Evidence,"timings.txt"));
        var samples=new Dictionary<string,List<double>>();
        async Task MeasureAsync(string name,Func<Task> run)
        {
            var watch=Stopwatch.StartNew();
            await run();
            if (!samples.TryGetValue(name,out var list)) samples[name]=list=new();
            list.Add(watch.Elapsed.TotalMilliseconds);
        }
        var sessions=new[]{new Session(),new Session(),new Session()};
        try
        {
            var clocks=sessions.Select(_=>Stopwatch.StartNew()).ToArray();
            await Task.WhenAll(sessions.Select(async (s,i)=> { await CatalogTests.Start(s); clocks[i].Stop(); }));
            log.WriteLine("Concurrent startup ms "+string.Join(" ",clocks.Select(w=>w.ElapsedMilliseconds)));
        }
        finally { foreach(var s in sessions) s.Dispose(); }

        using var session=new Session();
        var c=await CatalogTests.Start(session);
        var json=JObject.Parse(File.ReadAllText(CatalogTests.Fixture()));
        var schemas=(JObject)json["components"]!["schemas"]!;
        for(int i=0;i<80;i++) schemas["Address"+i]=schemas["CargoAddress"]!.DeepClone();
        var root=await PackTests.StarterAsync(c);
        var large=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".json");
        File.WriteAllText(large,json.ToString());
        try
        {
            await c.LoadAsync("dispatch",CatalogTests.Fixture(),true,default);
            await c.LoadAsync("large",large,true,default);
            var profile=(await c.ProfilesAsync(c.Revision,default)).First(p=>(string)p["id"]! =="csharp-net10");
            for(int i=0;i<6;i++)
            {
                PackGrant? grant=null;
                await MeasureAsync("validate",async ()=> {grant=await c.ValidatePackAsync(root,true,c.Revision,default);});
                await MeasureAsync("activate",()=>c.SetPackAsync(grant,c.Revision,default));
                await MeasureAsync("reload",async ()=>await c.SetPackAsync(
                    await c.ValidatePackAsync(root,true,c.Revision,default),c.Revision,default));
                await MeasureAsync("suggest",()=>c.SuggestAsync(CompletionTests.Parse("api:dispatch:get:"),c.Revision,default));
                foreach(var alias in new[]{"dispatch","large"})
                {
                    await MeasureAsync(alias+" list",()=>c.PageAsync(true,alias,"","",0,c.Revision,default));
                    Preview? preview=null;
                    await MeasureAsync(alias+" batch",async ()=> {preview=await c.BatchAsync(alias,null,profile,c.Revision,default);});
                    Assert.False(preview!.Incomplete);
                    var dir=Directory.CreateDirectory(Path.Combine(Evidence,Guid.NewGuid().ToString("N"))).FullName;
                    OutputPlan? plan=null;
                    await MeasureAsync(alias+" plan",async ()=> {plan=await OutputPlan.PrepareAsync(c,c.Revision,OutputTests.Project,
                        dir,preview.Files,false,default);});
                    await MeasureAsync(alias+" write",async ()=>Assert.DoesNotContain("Unattempted",await plan!.ExecuteAsync(true,OutputTests.Read,default)));
                }
                await c.SetPackAsync(null,c.Revision,default);
            }
            foreach(var pair in samples)
            {
                var values=pair.Value.OrderBy(x=>x).ToArray();
                log.WriteLine($"{pair.Key} {(values[2]+values[3])/2:F2} {values[5]:F2}");
            }
        }
        finally { Directory.Delete(root,true); File.Delete(large); }
    }
}
