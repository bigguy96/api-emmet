using ApiEmmet.VisualStudio.Backend;
using Newtonsoft.Json.Linq;
using Xunit;

public class ProjectTests
{
    private static readonly JObject[] Profiles={
        new() { ["id"]="modern",["targetFramework"]="net10.0" },
        new() { ["id"]="legacy",["targetFramework"]="net472" }
    };

    [Theory]
    [InlineData("net10.0","modern")]
    [InlineData("net472","legacy")]
    [InlineData("v4.7.2","legacy")]
    [InlineData("net10.0;net472",null)]
    [InlineData("net9.0",null)]
    [InlineData("",null)]
    [InlineData("$(Target)",null)]
    public void UsesOnlyExactDescriptors(string tfm,string? expected)
    {
        var project=new ProjectContext("source","id","App",tfm);
        Assert.Equal(expected,project.Select(Profiles,null,null));
        Assert.Equal("legacy",project.Select(Profiles,null,"legacy"));
        Assert.Equal("modern",project.Select(Profiles,"modern","legacy"));
    }

    [Fact]
    public void ConfigurationAndPlatformArePartOfTheReviewedContext()
    {
        var view=new object();
        ProjectContext Read(string config,string platform) =>
            new("file","id","App","net10.0",false,view,config,platform);
        var reviewed=Read("Debug","Any CPU");
        Assert.True(reviewed.Matches(Read("Debug","Any CPU")));
        Assert.False(reviewed.Matches(Read("Release","Any CPU")));
        Assert.False(reviewed.Matches(Read("Debug","x64")));
    }

    [Fact]
    public void MixedSolutionOwnershipAndSwitches()
    {
        var a=new ProjectContext("file","a","App","net10.0");
        var b=new ProjectContext("file","b","App","net472");
        Assert.NotEqual(a.Select(Profiles,null,null),b.Select(Profiles,null,null));
        Assert.False(a.Matches(b));
        var view=new object();
        var current=new ProjectContext("file","a","App","net10.0",false,view);
        Assert.True(current.IsCurrent("file",view));
        Assert.False(current.IsCurrent("switched",view));
        Assert.False(current.IsCurrent("file",new object()));
        Assert.False(a.Matches(new ProjectContext("other","a","App","net10.0")));
        Assert.False(a.Matches(new ProjectContext("file","a","App","net472")));
        Assert.Null(new ProjectContext("file","a|b","Shared","net472",true).Select(Profiles,null,null));
        Assert.Null(new ProjectContext("","a","App","net472").Select(Profiles,null,null));
    }
}
