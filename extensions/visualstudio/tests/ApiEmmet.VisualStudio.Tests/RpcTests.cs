using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ApiEmmet.VisualStudio.Backend;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ApiEmmet.VisualStudio.Tests;

public sealed class RpcTests
{
    internal static JObject Fixture => JObject.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures","protocol-v1.json")));

    private sealed class Feed : MemoryStream
    {
        internal readonly TaskCompletionSource<bool> Ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async Task<int> ReadAsync(byte[] b, int off, int count, CancellationToken token)
        {
            await Ready.Task;
            return Read(b, off, Math.Min(count, 7));
        }
        internal void Send(string text)
        {
            var data = Encoding.UTF8.GetBytes(text);
            Write(data,0,data.Length);
            Position=0;
            Ready.SetResult(true);
        }
    }

    private static string Frame(string body) => $"Content-Length: {Encoding.UTF8.GetByteCount(body)}\r\n\r\n{body}";
    private static string Result(string id) => Frame("{\"jsonrpc\":\"2.0\",\"id\":"+id+",\"result\":\"é\",\"future\":true}");

    [Fact]
    public async Task MatchesConcurrentRepliesByTypedId()
    {
        var feed = new Feed();
        using var client = new RpcClient(feed, new MemoryStream());
        var a = client.CallAsync("one", id:1);
        var b = client.CallAsync("two", id:"1");
        var c = client.CallAsync("three", id:3);
        feed.Send(Result("99")+Result("\"1\"")+Result("\"1\"")+Result("1"));
        Assert.Equal("é",(string?)await a);
        Assert.Equal("é",(string?)await b);
        await Assert.ThrowsAsync<EndOfStreamException>(()=>c);
        Assert.Equal(0,client.Pending);
    }

    [Theory]
    [InlineData("Content-Length: -1\r\n\r\n")]
    [InlineData("Content-Length: 0\r\n\r\n")]
    [InlineData("Content-Length: 16777217\r\n\r\n")]
    [InlineData("Content-Length: 1\r\nContent-Length: 1\r\n\r\n{")]
    [InlineData("Content-Length: 2\r\n\r\n[]")]
    [InlineData("Content-Length: 1\r\n\r\n{")]
    [InlineData("Content-Length: 3\r\n\r\n{}")]
    [InlineData("Content-Length: 2\r\n\r\n{}")]
    public async Task InvalidFrameFailsAllCalls(string message)
    {
        var feed = new Feed();
        using var client = new RpcClient(feed,new MemoryStream());
        var a=client.CallAsync("a");
        var b=client.CallAsync("b");
        feed.Send(message);
        await Assert.ThrowsAsync<EndOfStreamException>(()=>a);
        await Assert.ThrowsAsync<EndOfStreamException>(()=>b);
        Assert.Equal(0,client.Pending);
    }

    [Fact]
    public async Task RejectsHeaderAndRequestOverflow()
    {
        await Assert.ThrowsAsync<InvalidDataException>(()=>RpcClient.ReadFrameAsync(new MemoryStream(new byte[4096])));
        var feed = new Feed();
        using var client = new RpcClient(feed,new MemoryStream());
        await Assert.ThrowsAsync<InvalidDataException>(()=>client.CallAsync("test",new JObject {["x"]=new string('é',530000)}));
        Assert.Equal(0,client.Pending);
        feed.Send("");
    }

    [Fact]
    public async Task CancellationAndDeadlineIgnoreLateReplies()
    {
        var feed = new Feed();
        var sent = new MemoryStream();
        using var client = new RpcClient(feed,sent);
        using var cts = new CancellationTokenSource();
        var pending = client.CallAsync("test",token:cts.Token,id:41);
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>pending);
        await Assert.ThrowsAsync<TimeoutException>(()=>client.CallAsync("test",id:42,timeoutMs:50));
        var next=client.CallAsync("next",id:43);
        feed.Send(Result("41")+Result("42")+Result("43"));
        Assert.Equal("é",(string?)await next);
        var wire=new MemoryStream(sent.ToArray());
        await RpcClient.ReadFrameAsync(wire);
        Assert.True(JToken.DeepEquals(Fixture["cancellation"]!["notification"], await RpcClient.ReadFrameAsync(wire)));
    }

    [Theory]
    [InlineData(2,false)]
    [InlineData(1,true)]
    public async Task RefusesIncompatibleServer(int version,bool remote)
    {
        var feed=new Feed();
        using var client=new RpcClient(feed,new MemoryStream());
        var init=client.InitializeAsync(default);
        var response=Fixture["exchanges"]![0]!["response"]!;
        response["result"]!["protocolVersion"]=version;
        response["result"]!["capabilities"]!["remoteLoading"]=remote;
        feed.Send(Frame(response.ToString()));
        await Assert.ThrowsAsync<InvalidDataException>(()=>init);
    }

    [Fact]
    public async Task ErrorMessagesStayOutOfDiagnostics()
    {
        var feed=new Feed();
        using var client=new RpcClient(feed,new MemoryStream());
        var request=client.CallAsync("test");
        feed.Send(Frame("{\"jsonrpc\":\"2.0\",\"id\":1,\"error\":{\"code\":-32000,\"message\":\"SYNTHETIC_TOKEN\",\"data\":{\"code\":\"denied\"}}}"));
        var error = await Assert.ThrowsAsync<RpcError>(()=>request);
        Assert.DoesNotContain("SYNTHETIC_TOKEN",error.ToString());
        Assert.Equal("denied",(string?)error.Details!["code"]);
    }

    [Fact]
    public async Task RecognizesServerCancellation()
    {
        var feed=new Feed();
        using var client=new RpcClient(feed,new MemoryStream());
        var request=client.CallAsync("test",id:41);
        var reply=Fixture["cancellation"]!["response"]!;
        reply["error"]!["message"]="Canceled";
        feed.Send(Frame(reply.ToString()));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>request);
    }
}
