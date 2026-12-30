using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ApiEmmet.VisualStudio.Backend;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ApiEmmet.VisualStudio.Tests;

public sealed class PackTests
{
    internal static async Task<string> StarterAsync(Catalog c,string profile="csharp-net10")
    {
        var files=(JObject)await c.ReadAsync("template/scaffold",new JObject { ["id"]="starter",["profile"]=profile },c.Revision,default);
        var root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        foreach(var file in files.Properties())
        {
            var name=Path.GetFullPath(Path.Combine(root,file.Name));
            Assert.StartsWith(root+Path.DirectorySeparatorChar,name);
            Directory.CreateDirectory(Path.GetDirectoryName(name)!);
            File.WriteAllText(name,file.Value.ToString());
        }
        return root;
    }

    [Fact]
    public async Task RevalidateEachUse()
    {
        using var session=new Session();
        var c=await CatalogTests.Start(session);
        var builtins=await c.ReadAsync("template/packs",new JObject(),c.Revision,default);
        Assert.Equal(2,builtins["packs"]!.Count());
        await c.LoadAsync("dispatch",CatalogTests.Fixture(),true,default);
        var root=await StarterAsync(c);
        var file=Path.Combine(root,"csharp-service.sbn");
        try
        {
            var original=File.ReadAllText(file);
            var profile=(await c.ProfilesAsync(c.Revision,default)).Single(p=>(string)p["id"]! =="csharp-net10");
            Task<PackGrant> Validate()=>c.ValidatePackAsync(root,true,c.Revision,default);
            Task<Preview> Generate()=>c.GenerateAsync("api:dispatch:get:fetch_dispatch:csharp-service",profile,null,false,c.Revision,default);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>c.ValidatePackAsync(root,false,c.Revision,default));
            foreach(var bad in new[]{"{{ include '../outside.sbn' }}","{{ include 'csharp-service.sbn' }}","{{ system.exec 'x' }}", "{{", "{{ env.get 'X' }}"})
            {
                File.WriteAllText(file,bad);
                await Assert.ThrowsAsync<ChoiceRequired>(Validate);
            }
            File.WriteAllText(file,new string('x',65537));
            await Assert.ThrowsAsync<InvalidDataException>(Validate);
            File.WriteAllText(file,"// custom\n"+original);
            var v=c.Revision;
            await c.SetPackAsync(await Validate(),v,default);
            Assert.Throws<OperationCanceledException>(()=>c.Check(v));
            Assert.Contains("// custom",(await Generate()).Files[0].Code);
            var stale=await OutputPlan.PrepareAsync(c,c.Revision,OutputTests.Project,root,
                (await Generate()).Files,false,default);
            File.WriteAllText(file,original);
            Assert.Contains("Unattempted",await stale.ExecuteAsync(true,OutputTests.Read,default));
            Assert.Empty(Directory.GetFiles(root,"*.cs"));
            await Assert.ThrowsAsync<ChoiceRequired>(Generate);
            await c.SetPackAsync(await Validate(),c.Revision,default);
            Assert.DoesNotContain("// custom",(await Generate()).Files[0].Code);
            Directory.Move(root,root+"-moved");
            try
            {
                Directory.CreateDirectory(root);
                await Assert.ThrowsAsync<ChoiceRequired>(Validate);
            }
            finally { Directory.Delete(root+"-moved",true); }
            await c.SetPackAsync(null,c.Revision,default);
            Assert.Null(c.Pack);
        }
        finally { Directory.Delete(root,true); }
    }
}
