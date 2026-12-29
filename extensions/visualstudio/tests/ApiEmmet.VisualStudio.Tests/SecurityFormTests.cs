using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ApiEmmet.VisualStudio.Backend;
using Xunit;

namespace ApiEmmet.VisualStudio.Tests;

public class SecurityFormTests
{
    [Fact]
    public async Task InspectedChoicesControlGeneratedRequests()
    {
        using var session=new Session();
        var c=await CatalogTests.Start(session);
        foreach (var alias in new[]{"Smart","Authentication"})
            await c.LoadAsync(alias,Path.Combine(AppContext.BaseDirectory,"Fixtures",alias+".yaml"),true,default);
        var v=c.Revision;
        var p=(await c.ProfilesAsync(v,default))[0];
        async Task<GenerationForm> Load(string key) =>
            (await c.FormAsync("api:"+key+":csharp-service",p,null,v,default))!;
        var both=await Load("Smart:get:Both");
        Assert.Contains(" AND ",GenerationForm.Requirement(both.Alternatives.Single()));
        Assert.DoesNotContain("SYNTHETIC_",string.Join("",both.Headers.Select(both.Header)));
        Assert.Contains("Correlation",both.Header(both.Headers.First()));
        foreach(var include in new[]{true,false})
        {
            both.IncludeOptional=include;
            Assert.Equal(include,both.Summary().Contains("X-Extra"));
            var preview=await c.GenerateAsync("api:Smart:get:Both:csharp-service",p,null,false,v,default,form:both);
            var code=string.Join("",preview.Files.Select(f=>f.Code));
            Assert.Contains("X-Access",code);
            Assert.Contains("Bearer",code);
            Assert.Contains("X-Required",code);
            Assert.Equal(include,code.Contains("X-Extra"));
            Assert.DoesNotContain("DefaultRequestHeaders.Add",code);
        }
        var either=await Load("Smart:get:Either");
        Assert.Throws<ChoiceRequired>(()=>either.Options(either.Inspection));
        either.Alternative=42;
        Assert.Throws<ChoiceRequired>(()=>either.Options(either.Inspection));
        either.Alternative=1;
        Assert.Throws<ChoiceRequired>(()=>either.Options(both.Inspection));
        var publish=await Load("Authentication:post:Publish");
        Assert.Equal(3,publish.Alternatives.Length);
        Assert.DoesNotContain("SYNTHETIC_",publish.Inspection.ToString());
        foreach(int index in new[]{0,1,2})
        {
            publish.Alternative=index;
            Assert.Equal(index,(int)publish.Options(publish.Inspection)["authenticationAlternative"]!);
            var result=await c.GenerateAsync("api:Authentication:post:Publish:csharp-service",p,null,false,v,default,form:publish);
            Assert.False(result.Incomplete);
            Assert.NotEmpty(result.Files);
            Assert.DoesNotContain("SYNTHETIC_",result.Files[0].Code);
        }
        foreach(string name in new[]{"ReadOAuth","ReadOidc","Inherited"})
            Assert.Equal("credentialProvider",(await Load("Authentication:get:"+name)).Strategy);
        foreach(string name in new[]{"NoSecurity","ExplicitAnonymous"})
            Assert.False((await Load("Authentication:get:"+name)).Protected);
        Assert.DoesNotContain("credentialProvider",(await Load("Authentication:get:Digest")).Strategies);
        var conflict=await Load("Authentication:get:HeaderCollision");
        Assert.Throws<ChoiceRequired>(()=>conflict.Options(conflict.Inspection));
        Assert.Equal("ab  ",GenerationForm.Plain("ab\n\u202E"));
        Assert.Equal(240,GenerationForm.Plain(new string('A',10000)).Length);
        Assert.Equal("  ",GenerationForm.Plain("\u2028\u2029"));
        var unsafeMedia=publish.Inspection.DeepClone();
        unsafeMedia["requestBody"]!["content"]![0]!["contentType"]="application/json\r\nX-Bad";
        Assert.Throws<ChoiceRequired>(()=>new GenerationForm(unsafeMedia,p));
    }
}
