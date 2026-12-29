using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace ApiEmmet.VisualStudio.Backend;

internal sealed class Preview
{
    internal readonly List<(string Name,string Code)> Files=new();
    internal readonly string Metadata;
    internal readonly bool Incomplete;
    internal bool Insertable => !Incomplete && Files.Count==1;

    internal Preview(JToken result,JObject profile,string subject,JToken? endpoint)
    {
        var diagnostics=result["diagnostics"];
        Incomplete=diagnostics?.Any(x=>(string?)x["severity"]=="error")==true;
        if (result["files"] is not JArray && (string?)result["code"] is string code && code.Length>0)
            Files.Add(("Operation.cs",code));
        foreach (var field in new[]{"files","supportFiles"})
            if (result[field] is JArray files)
                foreach(var file in files)
                {
                    var name=(string?)file["fileName"] ?? "";
                    if (!Regex.IsMatch(name,@"\A[\w.-]{1,128}\.cs\z") || name.Contains(".."))
                    {
                        Incomplete=true;
                        name="Source "+(Files.Count+1);
                    }
                    if ((string?)file["code"] is string body && body.Length!=0) Files.Add((name,body));
                    else Incomplete=true;
                }
        if (Files.Count>256 || Files.Select(f=>f.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=Files.Count)
            Incomplete=true;
        Metadata=Display.Details(new JObject
        {
            ["subject"]=subject,["endpoint"]=result["endpoint"] ?? endpoint,
            ["template"]=result["template"] ?? "DTO",["diagnostics"]=diagnostics,
            ["files"]=new JArray(Files.Select(f=>f.Name)),["profile"]=profile
        });
    }
}

internal sealed class ChoiceRequired : Exception
{
    internal ChoiceRequired(string guidance) : base(guidance) { }
}

internal sealed partial class Catalog
{
    internal async Task<Preview> BatchAsync(string alias,string[]? schemas,JObject profile,long version,CancellationToken token)
    {
        if (!CanGenerate || !Supports("dtoGeneration")) throw new NotSupportedException();
        if (schemas!=null && (schemas.Length is 0 or >64 || schemas.Distinct(StringComparer.Ordinal).Count()!=schemas.Length))
            throw new ChoiceRequired("Select 1 to 64 different schemas.");
        var request=new JObject { ["alias"]=alias, ["options"]=new JObject { ["layout"]="multipleFiles",
            ["selection"]=new JObject { ["profile"]=profile["id"] } } };
        if (schemas!=null) request["schemas"]=new JArray(schemas);
        var result=await RenderAsync(schemas==null?"schema/generateAll":"schema/generateSelected",
            request,version,token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        return new Preview(result,profile,alias+" / "+(schemas==null?"All schemas":string.Join(", ",schemas)),null);
    }

    internal static void CheckChoices(JToken inspection,JObject? jsonOptions=null)
    {
        if (inspection["authentication"]?.Count()>1)
            throw new ChoiceRequired("Multiple security alternatives. Choose explicitly outside this MVP.");
        if ((bool?)inspection["endpoint"]?["upload"]==true || (bool?)inspection["endpoint"]?["download"]==true)
            throw new ChoiceRequired("Transfer options and stream ownership require explicit configuration outside this MVP.");
        if (jsonOptions!=null)
        {
            void RequireJson(JToken? content,string key)
            {
                if (content==null || !content.Any()) return;
                if (!content.Any(x=>string.Equals((string?)x["contentType"],"application/json",StringComparison.OrdinalIgnoreCase)))
                    throw new ChoiceRequired("JSON unavailable. Inspect the supported media types.");
                jsonOptions[key]="application/json";
            }
            RequireJson(inspection["requestBody"]?["content"],"requestMediaType");
            foreach(var response in inspection["responses"]!.Where(r=>r["statusCode"]!.ToString().StartsWith("2",StringComparison.Ordinal)))
                RequireJson(response["content"],"responseMediaType");
            return;
        }
        if (inspection["requestBody"]?["content"]?.Count()>1 ||
            inspection["responses"]!.Where(r=>r["statusCode"]!.ToString().StartsWith("2",StringComparison.Ordinal))
                .SelectMany(r=>r["content"]!).Select(m=>m["contentType"]!.ToString()).Distinct(StringComparer.OrdinalIgnoreCase).Count()>1)
            throw new ChoiceRequired("Multiple media types. Choose request and response media explicitly outside this MVP.");
    }

    internal async Task<Preview> GenerateAsync(string text,JObject profile,string? entry,
        bool dependencies,long version,CancellationToken token,bool json=false,GenerationForm? form=null)
    {
        if (!CanGenerate) throw new NotSupportedException();
        var selection=new JObject { ["profile"]=profile["id"] };
        var options=new JObject { ["selection"]=selection };
        var dto=new JObject { ["selection"]=selection, ["layout"]="multipleFiles" };
        var args=new JObject { ["abbreviation"]=text,["generationOptions"]=options };
        if (entry!=null) args["template"]=entry;
        var validation=await ReadAsync("abbreviation/validate",args,version,token).ConfigureAwait(false);
        if ((bool?)validation["valid"]!=true)
            throw new ChoiceRequired(validation["candidates"]?.Any()==true
                ? "Ambiguous operation. Qualify the alias and exact path with a template."
                : "Check the loaded alias, method, selector and template. Use api:alias:get:operation:csharp-service or api:alias:dto:Schema:model.");
        var endpoint=validation["endpoint"] as JObject;
        if (form!=null)
        {
            if (endpoint==null) throw new ChoiceRequired("Operation changed. Configure again.");
            var current=await InspectAsync(endpoint,version,token).ConfigureAwait(false);
            options.Merge(form.Options(current));
            var configured=await ReadAsync("abbreviation/validate",args,version,token).ConfigureAwait(false);
            if ((bool?)configured["valid"]!=true || !JToken.DeepEquals(endpoint["identity"],configured["endpoint"]?["identity"]))
                throw new ChoiceRequired("Operation changed. Configure again.");
        }
        else if (endpoint!=null && !dependencies)
        {
            var inspection=await InspectAsync(endpoint,version,token).ConfigureAwait(false);
            CheckChoices(inspection,json?options:null);
            if (!json && endpoint["generation"]?["supported"]?.Value<bool>()!=true)
                throw new ChoiceRequired("Unsupported operation. Inspect generation diagnostics in Browse Endpoints.");
        }
        if (dependencies || endpoint==null || text.EndsWith(":with-dtos",StringComparison.OrdinalIgnoreCase))
        {
            if (!Supports("dtoGeneration") || !profile["modes"]!.Values<string>().Contains("dto"))
                throw new NotSupportedException();
        }
        if (dependencies) args.Remove("template");
        args[dependencies?"options":"dtoOptions"]=dto;
        var result=await RenderAsync(dependencies?"schema/generateDependencies":"abbreviation/expand",
            args,version,token).ConfigureAwait(false);
        return new Preview(result,profile,text,endpoint?["identity"]);
    }
}
