using ApiEmmet.VisualStudio.Backend;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ApiEmmet.VisualStudio.Tests;

public sealed class EditorTests
{
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void RetainIndentAndNeighbors(string newline)
    {
        const string line="\t api:demo:get:/users/{id}:csharp-service; // α";
        var span=EditorText.Find(line,8,8,0)!.Value;
        Assert.Equal("api:demo:get:/users/{id}:csharp-service",span.Text);
        Assert.Equal(span,EditorText.Find(line,2,2,span.Text.Length)!.Value);
        var code=EditorText.Format("é\r\n中\n",line.Substring(0,span.Start),newline);
        Assert.Equal("\t é"+newline+"\t 中; // α",line.Remove(span.Start,span.Text.Length).Insert(span.Start,code));
        Assert.Null(EditorText.Find("xapi:get:name",4,4,0));
        Assert.Null(EditorText.Find("api:get:a api:get:b",7,0,19));
    }

    [Fact]
    public void UntitledEditorRequiresReferenceAndSelectionIdentity()
    {
        object v=new(), b=new(), s=new();
        var capture=(v,b,s,10,2,10);
        Assert.True(EditorText.SameContext(capture,capture));
        Assert.False(EditorText.SameContext(capture,(new object(),b,s,10,2,10)));
        Assert.False(EditorText.SameContext(capture,(v,new object(),s,10,2,10)));
        Assert.False(EditorText.SameContext(capture,(v,b,new object(),10,2,10)));
        Assert.False(EditorText.SameContext(capture,(v,b,s,9,2,10)));
        Assert.False(EditorText.SameContext(capture,(v,b,s,10,10,2)));
    }

    [Fact]
    public void NeverInsertPartialFiles()
    {
        var p=new Preview(JObject.Parse("{files:[{fileName:'../evil.cs',code:'a'},{fileName:'B.cs',code:'b'}]}"),new JObject(),"",null);
        Assert.Equal(2,p.Files.Count);
        Assert.False(p.Insertable);
        Assert.DoesNotContain("evil",p.Metadata);
        Assert.Throws<ChoiceRequired>(()=>Catalog.CheckChoices(JObject.Parse("{authentication:[{},{}]}")));
        Assert.Throws<ChoiceRequired>(()=>Catalog.CheckChoices(JObject.Parse("{requestBody:{content:[{},{}]}}")));
    }
}
