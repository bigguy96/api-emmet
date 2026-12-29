using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ApiEmmet.VisualStudio.Backend;
using Xunit;

namespace ApiEmmet.VisualStudio.Tests;

public class IntelligentTests
{
    [Fact]
    public async Task ConfigurationLifecycleAndTimings()
    {
        using var session=new Session();
        var c=await CatalogTests.Start(session);
        await c.LoadAsync("smart",Path.Combine(AppContext.BaseDirectory,"Fixtures","Smart.yaml"),true,default);
        var v=c.Revision;
        var profile=(await c.ProfilesAsync(v,default))[0];
        var samples=new System.Collections.Generic.Dictionary<string,System.Collections.Generic.List<double>>();
        async Task MeasureAsync(string label,Func<Task> action)
        {
            var watch=Stopwatch.StartNew();
            await action();
            if (!samples.TryGetValue(label,out var list)) samples[label]=list=new();
            list.Add(watch.Elapsed.TotalMilliseconds);
        }

        foreach(var op in new[]{"Both","Upload","Download"})
        {
            string text=$"api:smart:{(op=="Upload"?"post":"get")}:{op}:csharp-service";
            var initial=(await c.FormAsync(text,profile,null,v,default))!;
            var endpoint=(Newtonsoft.Json.Linq.JObject)initial.Inspection["endpoint"]!;
            for(int i=0;i<20;i++)
            {
                await MeasureAsync(op+" inspect",()=>c.InspectAsync(endpoint,v,default));
                await MeasureAsync(op+" configure",()=>c.FormAsync(text,profile,null,v,default));
                if (op=="Both")
                {
                    var old=initial.Options(initial.Inspection);
                    await MeasureAsync("change",()=>
                    {
                        initial.IncludeOptional=!initial.IncludeOptional;
                        Assert.False(Newtonsoft.Json.Linq.JToken.DeepEquals(old,initial.Options(initial.Inspection)));
                        return Task.CompletedTask;
                    });
                }
                await MeasureAsync(op+" generate",async ()=>
                {
                    var result=await c.GenerateAsync(text,profile,null,false,v,default,form:initial);
                    Assert.NotEmpty(result.Files);
                });
            }
        }
        using var log=new StreamWriter(Path.Combine(AppContext.BaseDirectory,"generation-timing.txt"));
        foreach(var pair in samples)
        {
            var times=pair.Value.OrderBy(x=>x).ToArray();
            log.WriteLine($"{pair.Key} 20 {(times[9]+times[10])/2:F4} {times[18]:F4} {times[19]:F4}");
        }
        c.Configure(v,(string)profile["id"]!,null);
        Assert.Throws<OperationCanceledException>(()=>c.Check(v));
        v=c.Revision;
        await c.ReloadAsync("smart",default);
        Assert.Throws<OperationCanceledException>(()=>c.Check(v));
        v=c.Revision;
        await c.UnloadAsync("smart",default);
        Assert.Throws<OperationCanceledException>(()=>c.Check(v));
    }

    [Fact]
    public async Task ProfileMatrix()
    {
        using var session=new Session();
        var c=await CatalogTests.Start(session);
        await c.LoadAsync("smart",Path.Combine(AppContext.BaseDirectory,"Fixtures","Smart.yaml"),true,default);
        var version=c.Revision;
        var root=Path.Combine(AppContext.BaseDirectory,"IntelligentEvidence");
        foreach(var profile in await c.ProfilesAsync(version,default))
        {
            foreach(string op in new[]{"GetWidget","Key","Bearer","Both","Either","Download","Create","Choose","Upload","Batch","Raw","Form"})
            {
                string method=op is "Create" or "Choose" or "Upload" or "Batch" or "Raw" or "Form" ? "post":"get";
                string text=$"api:smart:{method}:{op}:csharp-service:with-dtos";
                var form=(await c.FormAsync(text,profile,null,version,default))!;
                if (op=="Either") form.Alternative=1;
                if (op=="Choose")
                {
                    Assert.Equal(2,form.Requests.Count);
                    Assert.Equal(2,form.Responses.Count);
                    Assert.Throws<ChoiceRequired>(()=>form.Options(form.Inspection));
                    form.Request="application/xml";
                    form.Response="text/plain";
                    Assert.Throws<ChoiceRequired>(()=>form.Options(form.Inspection));
                    form.Request="text/plain";
                }
                Assert.Equal(op is "Raw" or "Upload" or "Batch",form.Upload);
                Assert.Equal(op=="Download",form.Streaming);
                if (op=="Raw") form.Ownership="transfer";
                if (op=="Download") form.Download="owned";
                var preview=await c.GenerateAsync(text,profile,null,false,version,default,form:form);
                Assert.False(preview.Incomplete,preview.Metadata);
                Assert.NotEmpty(preview.Files);
                var folder=Path.Combine(root,(string)profile["id"]!,op);
                Directory.CreateDirectory(folder);
                for(int i=0;i<preview.Files.Count;i++)
                    File.WriteAllText(Path.Combine(folder,i+".cs"),preview.Files[i].Code);
                string code=string.Join("",preview.Files.Select(f=>f.Code));
                Assert.Contains("CancellationToken",code);
                if (op=="Download") Assert.Contains("ResponseHeadersRead",code);
                if (op=="Batch") Assert.Contains("cover",code);
                if (op=="Form") Assert.Contains("FormUrlEncodedContent",code);
                if (op=="Either") Assert.Contains("Bearer",code);
            }
        }
    }
}
