using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ApiEmmet.VisualStudio.Backend;
using Xunit;

namespace ApiEmmet.VisualStudio.Tests;

[Collection("Reviewed output")]
public class OutputTests
{
    internal static readonly ProjectContext Project=new("code","owner","project","net10.0");
    internal static Task<ProjectContext> Read(CancellationToken _) => Task.FromResult(Project);

    [Fact]
    public async Task Gate()
    {
        using var session=new Session();
        var c=await CatalogTests.Start(session);
        var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))).FullName;
        Task<OutputPlan> Plan(params string[] names)=>OutputPlan.PrepareAsync(c,c.Revision,Project,dir,
            Array.ConvertAll(names,n=>(n,"exact Ω")),false,default);
        try
        {
            foreach(var bad in new[]{"../a.cs","/a.cs",@"C:\a.cs","a.cs:ads.cs","a.cs.","a.cs ","COM1.cs","nul.cs",
                "CON.foo.cs","..\\link.cs","a.txt","a.sbn","?x.cs",new string('x',250)+".cs"})
                await Assert.ThrowsAsync<InvalidDataException>(()=>Plan(bad));
            await Assert.ThrowsAsync<InvalidDataException>(()=>Plan("a.cs","A.cs"));
            await Assert.ThrowsAsync<InvalidDataException>(()=>OutputPlan.PrepareAsync(c,c.Revision,Project,dir,
                new[]{("Dto/other.sbn","x")},true,default));
            var original=new[]{("A.cs","exact Ω")};
            var plan=await OutputPlan.PrepareAsync(c,c.Revision,Project,dir,original,false,default);
            original[0]=("Evil.cs","changed");
            await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>plan.ExecuteAsync(false,Read,default));
            Assert.Empty(Directory.GetFiles(dir));
            Assert.Contains("Created  ",await plan.ExecuteAsync(true,Read,default));
            Assert.Equal("exact Ω",File.ReadAllText(Path.Combine(dir,"A.cs")));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>plan.ExecuteAsync(true,Read,default));
            Assert.True((await Plan("a.cs")).Conflict);
            var pending=await Plan("B.cs","C.cs");
            File.WriteAllText(Path.Combine(dir,"C.cs"),"keep");
            Assert.Contains("conflict",await pending.ExecuteAsync(true,Read,default));
            Assert.False(File.Exists(Path.Combine(dir,"B.cs")));
            Assert.Equal("keep",File.ReadAllText(Path.Combine(dir,"C.cs")));
            var stale=await Plan("B.cs");
            Assert.Contains("Project changed",await stale.ExecuteAsync(true,_=>Task.FromResult(
                new ProjectContext("code","owner","project","net10.0",configuration:"Release")),default));
            Assert.False(File.Exists(Path.Combine(dir,"B.cs")));
            stale=await Plan("B.cs");
            Assert.Contains("Project changed",await stale.ExecuteAsync(true,_=>Task.FromResult(
                new ProjectContext("other","owner","project","net10.0")),default));
            stale=await Plan("B.cs");
            c.Configure(c.Revision,null,null);
            Assert.Contains("stale",await stale.ExecuteAsync(true,Read,default));
            stale=await Plan("B.cs");
            Directory.Move(dir,dir+"-old");
            Directory.CreateDirectory(dir);
            Assert.Contains("Unattempted",await stale.ExecuteAsync(true,Read,default));
            Assert.Empty(Directory.GetFiles(dir));
            var first=await Plan("X.cs","Y.cs","Z.cs");
            var second=await Plan("X.cs");
            int call=0;
            var result=await first.ExecuteAsync(true,async token=>
            {
                if (++call==3)
                {
                    Assert.Contains("Another output",await second.ExecuteAsync(true,Read,token));
                    File.WriteAllText(Path.Combine(dir,"Y.cs"),"external");
                }
                return Project;
            },default);
            Assert.Contains("Created  ",result);
            Assert.Contains("Failed to create",result);
            Assert.Contains("Unattempted",result);
            Assert.Equal("external",File.ReadAllText(Path.Combine(dir,"Y.cs")));
            Assert.False(File.Exists(Path.Combine(dir,"Z.cs")));
            using var cancellation=new CancellationTokenSource();
            call=0;
            var partial=await Plan("M.cs","N.cs");
            Assert.Contains("Canceled",await partial.ExecuteAsync(true,token=>
            {
                if (++call==3) cancellation.Cancel();
                return Read(token);
            },cancellation.Token));
            Assert.True(File.Exists(Path.Combine(dir,"M.cs")));
            Assert.False(File.Exists(Path.Combine(dir,"N.cs")));
            foreach(var error in new Exception[]{new IOException("Disk full",unchecked((int)0x80070070)),new UnauthorizedAccessException()})
                Assert.Contains("Unattempted",await (await Plan("N.cs")).ExecuteAsync(true,_=>throw error,default));
            Assert.False(File.Exists(Path.Combine(dir,"N.cs")));
            var revoked=await Plan("N.cs");
            session.Revoke();
            Assert.Contains("Unattempted",await revoked.ExecuteAsync(true,Read,default));
            Assert.False(File.Exists(Path.Combine(dir,"N.cs")));
        }
        finally
        {
            Directory.Delete(dir,true);
            if (Directory.Exists(dir+"-old")) Directory.Delete(dir+"-old",true);
        }
    }

    [Fact]
    public void RejectJunction()
    {
        var root=Environment.GetEnvironmentVariable("API_EMMET_TEST_JUNCTION");
        if (!string.IsNullOrEmpty(root))
        {
            Assert.True((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0);
            Assert.Throws<InvalidDataException>(()=>LocalFile.DirectoryLease(root));
        }
    }
}
