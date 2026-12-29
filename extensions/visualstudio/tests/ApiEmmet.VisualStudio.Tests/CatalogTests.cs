using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using ApiEmmet.VisualStudio.Backend;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ApiEmmet.VisualStudio.Tests;

public sealed class CatalogTests
{
    internal static string Fixture(string name="courier.json") =>
        Path.Combine(AppContext.BaseDirectory,"Fixtures","Compatibility",name);
    internal static async Task<Catalog> Start(Session session)
    {
        session.SetContext("synthetic.sln");
        Assert.True(session.Authorize("synthetic.sln",session.Epoch));
        await session.StartAsync();
        return session.Current!;
    }

    [Fact]
    public async Task GrantsRaceReloadAndRecovery()
    {
        using var session=new Session();
        var c=await Start(session);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>c.LoadAsync("a",Fixture(),false,default));
        await Assert.ThrowsAsync<ArgumentException>(()=>c.LoadAsync("a:\nb",Fixture(),true,default));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>c.ReadAsync("api/load",null,0,default));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>c.ReadAsync("template/list",
            new JObject {["directories"]=new JArray("untrusted")},0,default));
        var file=Path.Combine(Path.GetTempPath(),"ß spec "+Guid.NewGuid()+".json");
        File.Copy(Fixture(),file);
        try
        {
            var first=c.LoadAsync("one",file,true,default);
            var duplicate=c.LoadAsync("ONE",file,true,default);
            await first;
            await Assert.ThrowsAsync<RpcError>(()=>duplicate);
            await c.LoadAsync("two",Fixture("archive.yaml"),true,default);
            await c.LoadAsync("three",Fixture("ledger.yaml"),true,default);
            await c.ReloadAsync("one",default);
            File.WriteAllText(file,"{");
            await Assert.ThrowsAsync<RpcError>(()=>c.ReloadAsync("one",default));
            Assert.Equal(3,c.Count);
            Assert.Contains(c.Summaries(),x=>x["status"]!.ToString().Contains("failed"));
            Assert.Equal(3,(await c.ReadAsync("api/list",null,c.Revision,default))["apis"]!.Count());
            File.Delete(file);
            await Assert.ThrowsAsync<InvalidDataException>(()=>c.ReloadAsync("one",default));
            File.Copy(Fixture(),file);
            await Assert.ThrowsAsync<InvalidDataException>(()=>c.ReloadAsync("one",default));
            var stale=c.Revision;
            await c.UnloadAsync("one",default);
            await Assert.ThrowsAsync<OperationCanceledException>(()=>c.ReadAsync("api/list",null,stale,default));
            await session.RestartAsync();
            Assert.Equal(0,session.Current!.Count);
            Assert.True(c.Lifetime.IsCancellationRequested);
            session.Revoke();
            Assert.Null(session.Current);
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void ConstrainLocalPaths()
    {
        foreach(var path in new[]{@"\\server\a.json","https://example.org/a.json",@"C:\a\..\b.json",
            @"C:\a:b.json","relative.yaml",Fixture("manifest.txt"),Fixture()})
            Assert.Throws<InvalidDataException>(()=>LocalFile.Open(path,1,null));
    }

    private sealed class Stall : MemoryStream
    {
        internal readonly TaskCompletionSource<bool> Handshake=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource<int> Stop=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async Task<int> ReadAsync(byte[] bytes,int start,int count,CancellationToken ct)
        {
            await Handshake.Task.ConfigureAwait(false);
            return Position==Length ? await Stop.Task.ConfigureAwait(false) : Read(bytes,start,count);
        }
    }

    [Theory]
    [InlineData("api/load","cancel")]
    [InlineData("api/load","switch")]
    [InlineData("api/load","close")]
    [InlineData("api/load","restart")]
    [InlineData("endpoint/search","revoke")]
    [InlineData("abbreviation/suggest","revoke")]
    [InlineData("abbreviation/suggest","switch")]
    [InlineData("abbreviation/suggest","restart")]
    [InlineData("abbreviation/expand","close")]
    [InlineData("abbreviation/expand","restart")]
    [InlineData("endpoint/inspect","switch")]
    [InlineData("abbreviation/validate","revoke")]
    public async Task PendingRequestsRespectInvalidation(string method,string reason)
    {
        var stream=new Stall();
        var json=@"{""jsonrpc"":""2.0"",""id"":1,""result"":{""serverName"":""ApiEmmet.Server"",""protocolVersion"":1,""capabilities"":{""remoteLoading"":false,""maxMessageBytes"":10000,""maxSpecificationBytes"":999999}}}";
        var frame=Encoding.ASCII.GetBytes($"Content-Length: {json.Length}\r\n\r\n"+json);
        using var sink=new MemoryStream();
        stream.Write(frame,0,frame.Length);
        stream.Position=0;
        using var rpc=new RpcClient(stream,sink);
        // The client starts its reader in the constructor. A peer cannot reply
        // until the initialize call has registered its request ID.
        var initialization=rpc.InitializeAsync(default);
        stream.Handshake.SetResult(true);
        await initialization;
        using var session=new Session();
        var live=await Start(session);
        using var epoch=CancellationTokenSource.CreateLinkedTokenSource(live.Lifetime);
        bool retired=false;
        var c=new Catalog(rpc,1,epoch.Token,()=>retired=true);
        await Assert.ThrowsAsync<NotSupportedException>(()=>c.ReadAsync("schema/list",null,0,default));
        var pending=method=="api/load" ? c.LoadAsync("a",Fixture(),true,default) :
            c.ReadAsync(method,null,0,default);
        for(int i=0;i<200 && !Encoding.ASCII.GetString(sink.ToArray()).Contains(method);i++) await Task.Delay(10);
        Assert.Contains(method,Encoding.ASCII.GetString(sink.ToArray()));
        switch(reason)
        {
            case "switch": session.SetContext("other.sln"); break;
            case "close": session.SetContext(null); break;
            case "revoke": session.Revoke(); break;
            case "restart": await session.RestartAsync(); break;
            default: epoch.Cancel(); break;
        }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>pending);
        Assert.Equal(method=="api/load",retired);
        Assert.Equal(0,rpc.Pending);
        stream.Stop.SetResult(0);
    }
}
