using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ApiEmmet.VisualStudio.Backend;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ApiEmmet.VisualStudio.Tests;

public sealed class CompletionWorkflowTests
{
    private static readonly string Root=Path.Combine(AppContext.BaseDirectory,"CompletionEvidence");

    [Fact]
    public async Task NativeSegmentsUseExistingGenerator()
    {
        using var session=new Session();
        var c=await CatalogTests.Start(session);
        await c.LoadAsync("dispatch",CatalogTests.Fixture(),true,default);
        foreach(var profile in await c.ProfilesAsync(c.Revision,default))
        {
            c.Configure(c.Revision,(string)profile["id"]!,"csharp-service");
            foreach(var example in new[]{
                "api:dispatch:get:fetch_dispatch:csharp-service:with-dtos",
                "api:dispatch:post:stage-dispatch:csharp-service:with-dtos",
                "api:dispatch:dto:DispatchRecord:model"})
            {
                string text="api";
                foreach(var segment in example.Split(':').Skip(1))
                {
                    var options=await c.SuggestAsync(CompletionTests.Parse(text+":"),c.Revision,default);
                    text+=":"+options.Single(x=>x.Value.Equals(segment,StringComparison.OrdinalIgnoreCase)).Value;
                }
                var fromSegments=await c.GenerateAsync(text,profile,null,false,c.Revision,default);
                var explicitResult=await c.GenerateAsync(example,profile,null,false,c.Revision,default);
                Assert.False(fromSegments.Incomplete);
                Assert.Equal(explicitResult.Files.ToArray(),fromSegments.Files.ToArray());
                string folder=Path.Combine(Root,(string)profile["id"]!,example.Split(':')[2]);
                Directory.CreateDirectory(folder);
                for(int i=0;i<fromSegments.Files.Count;i++)
                    File.WriteAllText(Path.Combine(folder,i+".cs"),fromSegments.Files[i].Code);
            }
        }
    }

    [Fact]
    public async Task CompletionMeasurements()
    {
        Directory.CreateDirectory(Root);
        string large=Path.Combine(Root,"many.json");
        var json=JObject.Parse(File.ReadAllText(CatalogTests.Fixture()));
        var paths=json["paths"]!;
        for(int i=0;i<1000;i++)
        {
            var route=paths["/dispatches/{tracking_id}"]!.DeepClone();
            route["get"]!["operationId"]="fetch_parcel"+i;
            paths["/parcels"+i+"/{tracking_id}"]=route;
        }
        File.WriteAllText(large,json.ToString());
        using var log=new StreamWriter(Path.Combine(Root,"timings.txt"));
        foreach(string input in new[]{CatalogTests.Fixture(),large})
        {
            var samples=new Dictionary<string,List<double>>();
            async Task Measure(string label,Func<Task> run)
            {
                var watch=Stopwatch.StartNew();
                await run();
                double ms=watch.Elapsed.TotalMilliseconds;
                if (!samples.TryGetValue(label,out var list)) samples[label]=list=new List<double>();
                list.Add(ms);
            }
            for(int run=0;run<4;run++)
            {
                using var s=new Session();
                var c=await CatalogTests.Start(s);
                await c.LoadAsync("dispatch",input,true,default);
                var revision=c.Revision;
                async Task Query(string text)
                {
                    var result=await c.SuggestAsync(CompletionTests.Parse(text),revision,default);
                    Assert.InRange(result.Length,1,Catalog.SuggestionLimit);
                }
                await Measure("initial",()=>Query("api:"));
                var profile=(await c.ProfilesAsync(revision,default))[0];
                for(int j=0;j<5;j++)
                {
                    await Measure("alias",()=>Query("api:dis"));
                    await Measure("method",()=>Query("api:dispatch:"));
                    await Measure("endpoint",()=>Query("api:dispatch:get:"));
                    await Measure("filter",()=>Query(input==large?"api:dispatch:get:fetch_parcel74":"api:dispatch:get:fetch"));
                    await Measure("schema",()=>Query("api:dispatch:dto:"));
                    await Measure("template",()=>Query("api:dispatch:get:fetch_dispatch:"));
                    await Measure("generation",()=>c.GenerateAsync("api:dispatch:GET:fetch_dispatch:csharp-service",
                        profile,null,false,revision,default));
                    using var cancel=new CancellationTokenSource();
                    var pending=c.SuggestAsync(CompletionTests.Parse("api:dispatch:"),revision,cancel.Token);
                    await Measure("cancel",async ()=>
                    {
                        cancel.Cancel();
                        try { await pending; } catch(OperationCanceledException) { }
                        // A fast server can win the cancellation race. The stalled transport
                        // test covers cancellation deterministically.
                        Assert.True(pending.IsCanceled || pending.Status==TaskStatus.RanToCompletion);
                    });
                    await Measure("rapid",async ()=>
                    {
                        foreach(var part in new[]{"f","fe","fet","fetc"})
                        {
                            using var obsolete=new CancellationTokenSource();
                            var query=c.SuggestAsync(CompletionTests.Parse("api:dispatch:get:"+part),revision,obsolete.Token);
                            obsolete.Cancel();
                            try { await query; } catch(OperationCanceledException) { }
                        }
                        await Query("api:dispatch:get:fetch");
                    });
                }
                await s.RestartAsync();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>Query("api:"));
            }
            log.WriteLine(Path.GetFileName(input)+" "+new FileInfo(input).Length);
            foreach(var row in samples)
            {
                var sorted=row.Value.OrderBy(x=>x).ToArray();
                int n=sorted.Length;
                log.WriteLine($"{row.Key} {n} {(sorted[(n-1)/2]+sorted[n/2])/2:F3} {sorted[(int)Math.Ceiling(n*.95)-1]:F3} {sorted[n-1]:F3}");
            }
        }
    }
}
