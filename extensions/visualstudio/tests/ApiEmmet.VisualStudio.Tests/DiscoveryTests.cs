using System.Threading.Tasks;
using ApiEmmet.VisualStudio.Backend;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ApiEmmet.VisualStudio.Tests;

public sealed class DiscoveryTests
{
    [Fact]
    public async Task InspectAndConfigure()
    {
        using var s=new Session();
        var c=await CatalogTests.Start(s);
        await c.LoadAsync("one",CatalogTests.Fixture(),true,default);
        long v=c.Revision;
        var page=await c.PageAsync(false,"one","dispatch","GET",0,v,default);
        var id=page.Rows[0]["identity"]!;
        Assert.Equal("GET",(string?)id["method"]);
        Assert.NotNull((await c.InspectAsync(page.Rows[0],v,default))["responses"]);
        Assert.Empty((await c.PageAsync(false,"one","dispatch","GET",20,v,default)).Rows);
        var schemas=await c.PageAsync(true,"one","Cargo", "",0,v,default);
        Assert.NotNull((await c.InspectAsync(schemas.Rows[0],v,default))["properties"]);
        var profiles=await c.ProfilesAsync(v,default);
        Assert.Equal(2,profiles.Length);
        foreach(var profile in profiles)
            Assert.Contains("csharp-service",await c.TemplatesAsync(profile,v,default));
        c.Configure(v,"csharp-net10","csharp-service");
        Assert.Throws<System.OperationCanceledException>(()=>c.Check(v));
    }

    [Fact]
    public void DiagnosticsDoNotEchoSecrets()
    {
        var unsafeData=JObject.Parse("{diagnostics:[{message:'password'}],code:'password'}");
        Assert.DoesNotContain("password",Display.Error(new RpcError(-32000,unsafeData)));
        unsafeData.Remove("code");
        unsafeData["description"]="<img src='https://example.invalid/never'>";
        var text=Display.Details(unsafeData);
        Assert.DoesNotContain("password",text);
        Assert.Contains("<img",text);
    }
}
