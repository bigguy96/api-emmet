using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace ApiEmmet.VisualStudio.Backend;

internal static class EditorText
{
    // A file path cannot identify a view or snapshot, especially for untitled buffers.
    internal static bool SameContext((object View,object Buffer,object Snapshot,int Caret,int Anchor,int End) captured,
        (object View,object Buffer,object Snapshot,int Caret,int Anchor,int End) current) =>
        ReferenceEquals(captured.View,current.View) && ReferenceEquals(captured.Buffer,current.Buffer) &&
        ReferenceEquals(captured.Snapshot,current.Snapshot) && captured.Caret==current.Caret &&
        captured.Anchor==current.Anchor && captured.End==current.End;

    private static readonly Regex Token=new(@"(?<![\w:/.-])api:[\w:./%~-]+(?:\{[\w.-]+\}[\w:./%~-]*)*(?=$|[\s;,)\]}])",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(50));

    internal static (int Start,string Text)? Find(string line,int caret,int start,int length)
    {
        if (line.Length>16384 || start<0 || start+length>line.Length) return null;
        if (length>0)
        {
            var selected=line.Substring(start,length);
            return selected.StartsWith("api:",StringComparison.OrdinalIgnoreCase) && !selected.Any(char.IsWhiteSpace)
                ? (start,selected) : null;
        }
        foreach (Match m in Token.Matches(line))
            if (m.Index<=caret && caret<=m.Index+m.Length) return (m.Index,m.Value);
        return null;
    }

    internal static string Format(string code,string prefix,string newline)
    {
        var indent=new string(prefix.TakeWhile(x=>x==' ' || x=='\t').ToArray());
        return code.Replace("\r\n","\n").Replace('\r','\n').TrimEnd('\n').Replace("\n",newline+indent);
    }
}
