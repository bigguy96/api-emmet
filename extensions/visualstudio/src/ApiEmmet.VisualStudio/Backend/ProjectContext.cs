using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ApiEmmet.VisualStudio.Backend;

internal sealed class ProjectContext
{
    private readonly string stamp;
    internal readonly string Project, Framework;
    private readonly bool ambiguous;

    internal ProjectContext(string document,string owner,string project,string framework,bool uncertain=false)
    {
        Project=project;
        Framework=framework;
        ambiguous=uncertain || string.IsNullOrWhiteSpace(document) || string.IsNullOrWhiteSpace(owner)
            || framework.Contains(";") || framework.Length==0;
        stamp=string.Join("\0",document,owner,project,framework,ambiguous.ToString());
    }

    internal bool Matches(ProjectContext other) => stamp==other.stamp;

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
