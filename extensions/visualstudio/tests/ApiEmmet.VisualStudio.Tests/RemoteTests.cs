using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ApiEmmet.VisualStudio.Backend;
using Xunit;

namespace ApiEmmet.VisualStudio.Tests;

[Collection("Reviewed output")]
public class RemoteTests
{
    private static async Task<string> SignalAsync(Process child)
    {
        var line=child.StandardError.ReadLineAsync();
        Assert.Same(line,await Task.WhenAny(line,Task.Delay(10000)));
        return await line ?? throw new EndOfStreamException();
    }

    [Fact]
    public async Task ExactDestinationAndTls()
    {
        foreach(var bad in new[]{"http://localhost/","file:///c:/x","https://foo/?token=test","https://u:p@host/x",
            "https://h/#frag","https://h/\n","https://h\\bad","not a url"})
            Assert.Throws<ChoiceRequired>(()=>Catalog.NormalizeHttps(bad));
        var folder=new DirectoryInfo(AppContext.BaseDirectory);
        var fixture=Path.GetFullPath(Path.Combine(folder.FullName,"../../../../HttpsFixture/bin",folder.Parent!.Name,"net10.0/HttpsFixture.dll"));
        var start=new ProcessStartInfo("dotnet","\""+fixture+"\" --allow-remote --max-spec-bytes 1048576 --http-timeout-seconds 3")
            { CreateNoWindow=true,UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true };
        start.EnvironmentVariables.Remove("API_EMMET_FIXTURE_PORT");
        using var child=Process.Start(start)!;
        try
        {
            var ports=(await SignalAsync(child)).Split(' ');
            Assert.Equal(4,ports.Length);
            using var rpc=new RpcClient(child.StandardOutput.BaseStream,child.StandardInput.BaseStream);
            await rpc.InitializeAsync(default,remote:true);
            using var life=new CancellationTokenSource();
            var c=new Catalog(rpc,1,life.Token,life.Cancel);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>c.RemoteAsync("api",ports[0]+"/spec",false,false,default));
            foreach(var dest in new[]{ports[1]+"/spec",ports[2]+"/spec",ports[3]+"/spec",ports[0]+"/redirect",ports[0]+"/large",ports[0]+"/bad"})
            {
                var error=await Assert.ThrowsAsync<RpcError>(()=>c.RemoteAsync("api",dest,false,true,default));
                Assert.DoesNotContain(dest,Display.Error(error));
                Assert.Equal(0,c.Count);
            }
            string url=ports[0]+"/once";
            var times=new double[6];
            for(int i=0;i<times.Length;i++)
            {
                var watch=Stopwatch.StartNew();
                await c.RemoteAsync("sample",ports[0]+"/spec",i!=0,true,default);
                times[i]=watch.Elapsed.TotalMilliseconds;
            }
            Array.Sort(times);
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"https-timing.txt"),string.Join(", ",times));
            await c.RemoteAsync("dispatch",url,false,true,default);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>c.ReloadAsync("dispatch",default));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>c.RemoteAsync("dispatch",ports[0]+"/spec",true,true,default));
            await Assert.ThrowsAsync<RpcError>(()=>c.RemoteAsync("dispatch",url,true,true,default));
            Assert.Equal(url,c.Remote("dispatch"));
            foreach(var p in await c.ProfilesAsync(c.Revision,default))
            {
                var preview=await c.GenerateAsync("api:dispatch:get:fetch_dispatch:csharp-service:with-dtos",p,null,false,c.Revision,default);
                Assert.NotEmpty(preview.Files);
                await AdvancedTests.SaveAsync(c,p,"remote",preview);
            }
            var timeout=await Assert.ThrowsAsync<RpcError>(()=>c.RemoteAsync("slow",ports[0]+"/stall",false,true,default));
            Assert.Contains("downloadTimeout",timeout.Details!.ToString());
            Assert.Equal("pending",await SignalAsync(child));
            var work=c.RemoteAsync("slow",ports[0]+"/stall",false,true,default);
            Assert.Equal("pending",await SignalAsync(child));
            life.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>work);
            Assert.Equal(0,rpc.Pending);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>c.RemoteAsync("dispatch",url,true,true,default));
        }
        finally { if (!child.WaitForExit(3000)) child.Kill(); }
    }

    [Fact]
    public async Task RestartRevokesHttps()
    {
        using var session=new Session();
        var c=await CatalogTests.Start(session);
        Assert.False(c.Supports("remoteLoading"));
        await session.EnableHttpsAsync(c,true);
        Assert.True(session.Current!.Supports("remoteLoading"));
        await session.RestartAsync();
        Assert.False(session.Current!.Supports("remoteLoading"));
    }
}
