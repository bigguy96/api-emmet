using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ApiEmmet.VisualStudio.Backend;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ApiEmmet.VisualStudio.Tests;

public sealed class ProcessTests
{
    private static void Match(JToken expected,JToken actual)
    {
        if (expected is JObject obj)
        {
            foreach (var p in obj.Properties())
            {
                Assert.NotNull(actual[p.Name]);
                Match(p.Value,actual[p.Name]!);
            }
        }
        else if (expected is JArray items)
        {
            Assert.Equal(items.Count,Assert.IsType<JArray>(actual).Count);
            for (int i=0;i<items.Count;i++) Match(items[i],actual[i]!);
        }
        else Assert.True(JToken.DeepEquals(expected,actual), $"Expected {expected}, got {actual}");
    }

    [Fact]
    public async Task ReplaysSharedV1AgainstBundledProcess()
    {
        using var owner = OwnedProcess.Start(default);
        using var process = Process.GetProcessById(owner.Id);
        foreach (var item in (JArray)RpcTests.Fixture["exchanges"]!)
        {
            var request = item["request"]!;
            var expected = item["response"]!;
            var id = ((JValue)request["id"]!).Value!;
            var method = (string)request["method"]!;
            var args = (JObject?)request["params"];
            if (method=="api/load")
                args!["path"] = Path.Combine(AppContext.BaseDirectory,(string)args["path"]!);
            var call = method=="initialize" ? owner.Client.InitializeAsync(default,id)
                : owner.Client.CallAsync(method,args,id:id);
            if (expected["error"] is JToken error)
            {
                var failure = await Assert.ThrowsAsync<RpcError>(()=>call);
                Assert.Equal((int)error["code"]!,failure.Code);
                Match(error["data"]!,failure.Details!);
                continue;
            }
            var actual = await call;
            Match(expected["result"]!,actual);
            if (item["codeSha256"] is JToken digest)
            {
                using var sha = System.Security.Cryptography.SHA256.Create();
                var code = actual["code"]!.ToString().Replace("\r\n","\n");
                Assert.Equal(digest.ToString(),BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(code))).Replace("-","").ToLowerInvariant());
            }
            if (item["contains"] is JToken marker) Assert.Contains((string)marker!,actual.ToString());
        }
        Assert.True(process.WaitForExit(5000));
        Assert.True(await owner.WaitForCleanExitAsync(5000));
    }

    [Fact]
    public async Task SessionsAreIndependentAndContained()
    {
        using var a = OwnedProcess.Start(default);
        using var b = OwnedProcess.Start(default);
        await Task.WhenAll(a.Client.InitializeAsync(default),b.Client.InitializeAsync(default));
        var file = Path.Combine(AppContext.BaseDirectory,@"Fixtures\Compatibility\courier.json");
        await a.Client.CallAsync("api/load",new JObject {["alias"]="test",["path"]=file});
        Assert.Empty((JArray)(await b.Client.CallAsync("api/list"))["apis"]!);
        using var child = Process.GetProcessById(a.Id);
        a.Dispose();
        Assert.True(child.WaitForExit(5000));
        Assert.True(await b.StopAsync());
    }

    [Fact]
    public async Task SessionRequiresFreshConsentAndCoalescesStartup()
    {
        using var session = new Session();
        session.SetContext(@"C:\test.sln");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>session.StartAsync());
        Assert.Null(session.ProcessId);
        long epoch=session.Epoch;
        Assert.False(session.Authorize("wrong",epoch));
        Assert.True(session.Authorize(@"C:\test.sln",epoch));
        Assert.Null(session.ProcessId);
        foreach (Permission permission in Enum.GetValues(typeof(Permission)))
            Assert.Equal(permission==Permission.StartBackend, session.Allows(permission));
        var first=session.StartAsync();
        Assert.Same(first,session.StartAsync());
        await first;
        Assert.Equal(SessionState.Ready,session.State);
        using var child=Process.GetProcessById(session.ProcessId!.Value);
        await session.RestartAsync();
        Assert.True(child.HasExited);
        Assert.NotEqual(child.Id,session.ProcessId);
        session.SetContext(@"C:\second.sln");
        await session.WaitForIdleAsync();
        Assert.False(session.Authorize(@"C:\second.sln",epoch));
        Assert.Equal(SessionState.Disabled,session.State);
        Assert.Null(session.ProcessId);
        session.Dispose();
        Assert.Equal(SessionState.Disposed,session.State);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>session.RestartAsync());
    }

    [Fact]
    public async Task ExitIsDetectedAndRequiresExplicitRestart()
    {
        using var session=new Session();
        session.SetContext("a");
        Assert.True(session.Authorize("a",session.Epoch));
        await session.StartAsync();
        using var child=Process.GetProcessById(session.ProcessId!.Value);
        child.Kill();
        for(int i=0;i<100 && session.State!=SessionState.Faulted;i++) await Task.Delay(50);
        Assert.Equal(SessionState.Faulted,session.State);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>session.StartAsync());
        await session.RestartAsync();
        Assert.Equal(SessionState.Ready,session.State);
        session.Dispose();
        await session.WaitForIdleAsync();
    }

    [Fact]
    public async Task SwitchingWhileStartingInvalidatesLateWork()
    {
        using var session=new Session();
        session.SetContext("test");
        Assert.True(session.Authorize("test",session.Epoch));
        var started=session.StartAsync();
        session.SetContext(null);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>started);
        Assert.Equal(SessionState.Disabled,session.State);
        Assert.Null(session.ProcessId);
    }

    [Fact]
    public void UnexpectedInstallationContentFailsClosed()
    {
        var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")));
        try
        {
            string dir = root.CreateSubdirectory("backend").FullName;
            File.WriteAllText(Path.Combine(dir,"ApiEmmet.Server.exe"),"wrong content");
            using var inventory = typeof(Installation).Assembly.GetManifestResourceStream("BackendInventory")!;
            Assert.Throws<InvalidDataException>(()=>Installation.Verify(root.FullName,inventory,default));
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public void RejectsLinkedBackend()
    {
        var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")));
        var link = Path.Combine(root.FullName,"backend");
        var target = root.CreateSubdirectory("target");
        try
        {
            using var junction = Process.Start(new ProcessStartInfo(
                Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe"),
                "-NoProfile -NonInteractive -Command \"New-Item -ItemType Junction -Path .\\backend -Target .\\target -ErrorAction Stop\"")
                { WorkingDirectory=root.FullName, UseShellExecute=false, CreateNoWindow=true });
            Assert.True(junction.WaitForExit(15000));
            Assert.Equal(0,junction.ExitCode);
            var fixture=Path.Combine(target.FullName,"linked.json");
            File.Copy(CatalogTests.Fixture(),fixture);
            try { Assert.Throws<InvalidDataException>(()=>LocalFile.Open(Path.Combine(link,"linked.json"),100000,null)); }
            finally { File.Delete(fixture); }
            using var inventory = typeof(Installation).Assembly.GetManifestResourceStream("BackendInventory")!;
            Assert.Throws<InvalidDataException>(()=>Installation.Verify(root.FullName,inventory,default));
        }
        finally
        {
            if (Directory.Exists(link)) Directory.Delete(link);
            target.Delete();
            root.Delete();
        }
    }

    [Theory]
    [InlineData("../untrusted.exe")]
    [InlineData("C:/override.exe")]
    [InlineData("sub/../escape")]
    public void RejectsInventoryTraversal(string name)
    {
        using var inventory = new MemoryStream(Encoding.UTF8.GetBytes(new string('a',64)+" "+name));
        Assert.Throws<InvalidDataException>(()=>Installation.Verify(AppContext.BaseDirectory,inventory,default));
    }
}
