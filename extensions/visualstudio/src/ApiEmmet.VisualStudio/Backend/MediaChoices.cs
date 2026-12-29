using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ApiEmmet.VisualStudio.Backend;

internal sealed partial class GenerationForm
{
    internal readonly Dictionary<string,JToken> Requests=new(StringComparer.OrdinalIgnoreCase);
    internal readonly Dictionary<string,JToken> Responses=new(StringComparer.OrdinalIgnoreCase);
    internal string? Request,Response;
    internal string Ownership="preserve",Download="destination";
    internal bool Metadata=true;

    internal bool Upload => Request!=null && Requests.TryGetValue(Request,out var transfer) &&
        ((string?)transfer["kind"]=="binary" || transfer["fields"]!.Any(f=>(string?)f["kind"]=="file"));
    internal bool Streaming => Response!=null && Responses.TryGetValue(Response,out var transfer) &&
        (string?)transfer["kind"]=="binary";

    private void LoadMedia(JObject profile)
    {
        var capabilities=profile["capabilities"]!.Values<string>().ToArray();
        void Collect(JToken? content,Dictionary<string,JToken> choices)
        {
            if (content==null || !content.Any()) return;
            var supported=new Dictionary<string,JToken>(StringComparer.OrdinalIgnoreCase);
            foreach(var media in content)
            {
                if (media["transfer"] is not JObject transfer || (bool?)transfer["supported"]!=true ||
                    !capabilities.Contains((string?)transfer["kind"])) continue;
                var name=(string)media["contentType"]!;
                if (name.Length==0 || Plain(name)!=name || supported.ContainsKey(name))
                    throw new ChoiceRequired("Unsafe or ambiguous media type. Review the specification.");
                supported.Add(name,transfer);
            }
            if (choices.Count==0)
                foreach(var entry in supported) choices.Add(entry.Key,entry.Value);
            else
                foreach(var key in choices.Keys.Except(supported.Keys,StringComparer.OrdinalIgnoreCase).ToArray()) choices.Remove(key);
            if (choices.Count is 0 or >64) throw new ChoiceRequired("No common supported media type or too many choices. Inspect the operation.");
        }
        Collect(Inspection["requestBody"]?["content"],Requests);
        foreach(var response in Inspection["responses"]!)
        {
            var status=(string)response["statusCode"]!;
            if (status.Length==3 && status[0]=='2' && status is not ("204" or "205"))
                Collect(response["content"],Responses);
        }
        Request=Requests.Count==1 ? Requests.Keys.Single() : null;
        Response=Responses.Count==1 ? Responses.Keys.Single() : null;
    }

    private void MediaOptions(JObject options)
    {
        void Require(string key,string? value,Dictionary<string,JToken> choices)
        {
            if (choices.Count==0 && value==null) return;
            if (value==null || !choices.ContainsKey(value)) throw new ChoiceRequired("Choose a supported request and response format.");
            options[key]=value;
        }
        Require("requestMediaType",Request,Requests);
        Require("responseMediaType",Response,Responses);
        if (Upload)
        {
            if (Ownership is not ("preserve" or "transfer") || !Inspection["streamOwnerships"]!.Values<string>().Contains(Ownership))
                throw new ChoiceRequired("Select a supported upload stream ownership.");
            options["streamOwnership"]=Ownership;
        }
        if (Streaming)
        {
            if (Download is not ("owned" or "destination") || !Inspection["downloadStrategies"]!.Values<string>().Contains(Download))
                throw new ChoiceRequired("Select a supported download strategy.");
            options["downloadStrategy"]=Download;
            options["includeDownloadMetadata"]=Metadata;
        }
    }
}
