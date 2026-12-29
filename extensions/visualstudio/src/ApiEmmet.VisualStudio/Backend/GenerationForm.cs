using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace ApiEmmet.VisualStudio.Backend;

// Only selections from the current authorized inspection cross the RPC boundary.
internal sealed partial class GenerationForm
{
    internal readonly JToken Inspection;
    internal readonly JToken[] Alternatives, Headers;
    internal readonly string[] Strategies;
    internal readonly bool Protected;
    internal string? Strategy;
    internal int? Alternative;
    internal bool IncludeOptional=true;

    internal GenerationForm(JToken inspection,JObject profile)
    {
        Inspection=inspection;
        LoadMedia(profile);
        Alternatives=inspection["authentication"]!.ToArray();
        Headers=inspection["parameters"]!.Where(h=>(string?)h["location"]=="header").ToArray();
        if (Alternatives.Length>64 || Headers.Length>128) throw new ChoiceRequired("Too many security alternatives or headers to review safely.");
        Protected=Alternatives.Any(a=>a["requirements"]!.Any());
        Strategies=inspection["authenticationStrategies"]!.Values<string>()
            .Where(s=>s is "credentialProvider" or "requestCallback" or "httpClientHandler")
            .Where(s=>s=="credentialProvider" ? Alternatives.Any(Available) : Alternatives.Length==1)
            .Cast<string>().ToArray();
        if (Protected)
        {
            if (!profile["capabilities"]!.Values<string>().Contains("authentication") || Strategies.Length==0)
                throw new ChoiceRequired("No supported authentication strategy. Review security requirements in Browse Endpoints.");
            Strategy=Strategies.Contains("credentialProvider") ? "credentialProvider" : Strategies.First();
        }
        if (Alternatives.Length==1) Alternative=(int)Alternatives[0]["index"]!;
    }

    internal static bool Available(JToken option) => (bool?)option["anonymous"]==true || (bool?)option["providerSupported"]==true;

    internal static string Plain(object? value)
    {
        string text=value?.ToString() ?? "";
        return new string(text.Take(240).Select(c=>char.IsControl(c) || c is '\u2028' or '\u2029' ||
            char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format ? ' ' : c).ToArray());
    }

    internal static string Requirement(JToken item) =>
        Plain(item["index"])+" - "+((bool?)item["anonymous"]==true ? "Anonymous" :
        string.Join(" AND ",item["requirements"]!.Take(32).Select(r=>
            $"{Plain(r["schemeId"])} ({Plain(r["kind"])} {Plain(r["location"])} {Plain(r["name"])} {Plain(r["bearerFormat"])}) "+
            Plain(string.Join(", ",r["scopes"]!.Values<string>())))));

    private static bool Manages(JToken requirement,string name) =>
        (string?)requirement["location"]=="header" ? string.Equals(name,(string?)requirement["name"],StringComparison.OrdinalIgnoreCase) :
        (string?)requirement["type"]!="apiKey" && name.Equals("Authorization",StringComparison.OrdinalIgnoreCase);

    internal string Header(JToken h)
    {
        var managed=Alternatives.Any(a=>a["requirements"]!.Any(r=>Manages(r,(string)h["name"]!)));
        return $"{Plain(h["name"])} ({((bool)h["required"]!?"required":"optional")}, "+
            $"{Plain(h["schema"]?["reference"] ?? h["schema"]?["types"] ?? h["content"])}, "+
            $"{Plain(h["style"] ?? "simple")}, explode={h["explode"]}) "+
            (managed?"[authentication header in at least one alternative] ":"")+Plain(h["description"]);
    }

    internal string Summary()
    {
        var options=Options(Inspection);
        var selected=Alternatives.FirstOrDefault(a=>(int?)a["index"]==Alternative);
        string security=selected==null || !Protected ? "Anonymous" : Requirement(selected);
        var included=Headers.Where(h=>IncludeOptional || (bool)h["required"]!).Select(h=>Plain(h["name"]));
        return security+"\r\n"+(Headers.Length==0?"":"Headers "+string.Join(", ",included)+"\r\n")+Display.Details(options);
    }

    internal JObject Options(JToken current)
    {
        if (!JToken.DeepEquals(current,Inspection)) throw new ChoiceRequired("Operation changed. Reopen generation.");
        var result=new JObject();
        if (Headers.Any(h=>!(bool)h["required"]!)) result["includeOptionalHeaders"]=IncludeOptional;
        if (Protected)
        {
            var selected=Alternatives.SingleOrDefault(a=>(int?)a["index"]==Alternative);
            if (selected==null || !Strategies.Contains(Strategy!) || Strategy=="credentialProvider" && !Available(selected))
                throw new ChoiceRequired("Select one supported authentication alternative or configure external authentication.");
            if (Headers.Any(h=>(IncludeOptional || (bool)h["required"]!) &&
                selected["requirements"]!.Any(r=>Manages(r,(string)h["name"]!))))
                throw new ChoiceRequired("Authentication header conflict. Exclude optional headers or correct the specification.");
            result["authentication"]=Strategy;
            if (Alternatives.Length>1) result["authenticationAlternative"]=Alternative;
        }
        MediaOptions(result);
        return result;
    }
}

internal sealed partial class Catalog
{
    internal async Task<GenerationForm?> FormAsync(string text,JObject profile,string? entry,long version,CancellationToken token)
    {
        var args=new JObject { ["abbreviation"]=text, ["generationOptions"]=new JObject {
            ["selection"]=new JObject { ["profile"]=profile["id"] } } };
        if (entry!=null) args["template"]=entry;
        var validation=await ReadAsync("abbreviation/validate",args,version,token).ConfigureAwait(false);
        if ((bool?)validation["valid"]!=true) throw new ChoiceRequired("Check the loaded alias, method, operation and template. Use a qualified path for ambiguous operations.");
        if (validation["endpoint"] is not JObject endpoint) return null;
        var info=await InspectAsync(endpoint,version,token).ConfigureAwait(false);
        if (!Supports("authenticationGeneration") || !Supports("fileTransferGeneration")) throw new NotSupportedException();
        return new GenerationForm(info,profile);
    }
}
