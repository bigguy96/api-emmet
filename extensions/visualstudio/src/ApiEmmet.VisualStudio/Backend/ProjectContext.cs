using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ApiEmmet.VisualStudio.Backend;

internal sealed class ProjectContext
{
    private readonly string stamp;
    private readonly object? view;
    private readonly string path;
    internal readonly string Project, Framework;
    private readonly bool ambiguous;

    internal ProjectContext(string document,string owner,string project,string framework,bool uncertain=false,
        object? view=null,string configuration="",string platform="")
    {
        Project=project;
        this.view=view;
        path=document;
        Framework=framework;
        ambiguous=uncertain || string.IsNullOrWhiteSpace(document) || string.IsNullOrWhiteSpace(owner)
            || framework.Contains(";") || framework.Length==0;
        stamp=string.Join("\0",document,owner,project,framework,ambiguous.ToString(),configuration,platform);
    }

    internal bool Matches(ProjectContext other) => view==other.view && stamp==other.stamp;

    internal bool IsCurrent(string? document,object? active) => view==active &&
        (view==null ? string.IsNullOrEmpty(document) : path.Length!=0 && string.Equals(path,document,StringComparison.OrdinalIgnoreCase));

    internal string? Select(IEnumerable<JObject> profiles,string? request,string? manual)
    {
        if (request!=null || manual!=null) return request ?? manual;
        if (ambiguous) return null;
        var tfm=Framework.Trim();
        if (tfm.StartsWith("v4.",StringComparison.OrdinalIgnoreCase))
            tfm="net"+tfm.Substring(1).Replace(".","");
        return (string?)profiles.SingleOrDefault(p=>string.Equals((string?)p["targetFramework"],tfm,
            StringComparison.OrdinalIgnoreCase))?["id"];
    }
}
