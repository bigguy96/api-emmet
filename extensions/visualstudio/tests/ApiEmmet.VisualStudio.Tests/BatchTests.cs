using System;
using System.Threading;
using System.Threading.Tasks;
using ApiEmmet.VisualStudio.Backend;
using Xunit;

namespace ApiEmmet.VisualStudio.Tests;

public class BatchTests
{
    [Fact]
    public async Task ResolveOnceAndBlockPartialOutput()
    {
        using var session=new Session();
        var c=await CatalogTests.Start(session);
        await c.LoadAsync("dispatch",CatalogTests.Fixture(),true,default);
        await c.LoadAsync("tree",CatalogTests.Fixture("archive.yaml"),true,default);
        var v=c.Revision;
        foreach(var p in await c.ProfilesAsync(v,default))
        {
            var selected=await c.BatchAsync("dispatch",new[]{"DispatchRecord","CargoAddress"},p,v,default);
            Assert.False(selected.Incomplete,selected.Metadata);
            Assert.True(selected.Files.Count>=2);
            Assert.False((await c.BatchAsync("dispatch",null,p,v,default)).Incomplete);
            Assert.True((await c.BatchAsync("tree",null,p,v,default)).Incomplete);
            Assert.False((await c.BatchAsync("tree",new[]{"FolderNode"},p,v,default)).Incomplete);
            await Assert.ThrowsAsync<ChoiceRequired>(()=>c.BatchAsync("tree",new[]{"x","x"},p,v,default));
            await Assert.ThrowsAsync<ChoiceRequired>(()=>c.BatchAsync("tree",new string[65],p,v,default));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>c.BatchAsync("tree",null,p,v,new CancellationToken(true)));
        }
    }
}
