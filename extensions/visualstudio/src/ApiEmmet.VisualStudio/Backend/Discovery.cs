using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace ApiEmmet.VisualStudio.Backend;

internal sealed partial class Catalog
{
    internal string? Profile { get; private set; }
    internal string? Template { get; private set; }
    internal bool CanGenerate => Supports("generationProfiles") && Supports("templatePacks") &&
        (int?)rpc.Capabilities?["templateContextVersion"]==1;

    internal void Configure(long version, string? profile, string? template)
    {
        lock (sources)
        {
            Check(version);
            Profile=profile;
            Template=template;
            ++revision;
        }
    }

    internal async Task<JObject[]> ProfilesAsync(long version,CancellationToken token)
    {
        if (!CanGenerate) throw new NotSupportedException();
        var profiles=await ReadAsync("profile/list",null,version,token).ConfigureAwait(false);
        return profiles.OfType<JObject>().Where(x=>(string?)x["id"] is "csharp-net10" or "csharp-net472").ToArray();
    }

    internal async Task<string[]> TemplatesAsync(JObject profile,long version,CancellationToken token)
    {
        if (!CanGenerate) throw new NotSupportedException();
        var response=await ReadAsync("template/list",null,version,token).ConfigureAwait(false);
        var modes=profile["modes"]!.Values<string>();
        var active=Pack;
        if (active!=null)
        {
            if (!active.Manifest["profiles"]!.Values<string>().Contains((string)profile["id"]!)) return Array.Empty<string>();
            modes=modes.Intersect(active.Manifest["modes"]!.Values<string>());
        }
        return response["templates"]!.Select(t=>t.ToString())
            .Where(name=>name.StartsWith("csharp-",StringComparison.Ordinal) && modes.Contains(name.Substring(7))).ToArray();
    }

    internal const int PageSize=20;
    internal async Task<(JObject[] Rows,int Total)> PageAsync(bool schemas,string alias,
        string query,string method,int offset,long version,CancellationToken token)
    {
        bool search=query.Length!=0 || method.Length!=0;
        bool ranked=search && !schemas;
        var args=new JObject { ["alias"]=alias, ["limit"]=ranked ? 200 : PageSize };
        if (!ranked) args["offset"]=offset;
        if (query.Length>0) args["query"]=query;
        if (method.Length>0) args["method"]=method;
        var response=await ReadAsync((schemas?"schema/":"endpoint/")+(search?"search":"list"),
            args,version,token).ConfigureAwait(false);
        var rows=(JArray)response[schemas?"schemas":"endpoints"]!;
        return (rows.OfType<JObject>().Skip(ranked?offset:0).Take(PageSize).ToArray(),
            ranked?rows.Count:response.Value<int>("total"));
    }

    internal Task<JToken> InspectAsync(JObject row,long version,CancellationToken token)
    {
        if (row["identity"] is JObject id)
            return ReadAsync("endpoint/inspect",new JObject { ["alias"]=id["alias"],
                ["method"]=id["method"], ["path"]=id["path"] },version,token);
        return ReadAsync("schema/inspect",new JObject { ["alias"]=row["alias"],
            ["schema"]=row["name"] },version,token);
    }
}

internal static class Display
{
    // Never forward backend exception messages, stack traces, or diagnostic text.
    internal static string Details(JToken value)
    {
        var copy=value.DeepClone();
        foreach (var p in copy.SelectTokens("$..diagnostics[*]").OfType<JObject>())
            p.Remove("message");
        var text=copy.ToString();
        return text.Length<=65536 ? text : text.Substring(0,65536)+"\n[Details truncated]";
    }

    internal static string Error(Exception e) => e switch
    {
        ChoiceRequired choice => choice.Message,
        UnauthorizedAccessException => "Access denied. Select and authorize a local specification.",
        TimeoutException => "Backend timeout. Check status and restart if disconnected.",
        InvalidDataException => "Check the local file type, size, links, locks and identity. Reselect replaced files.",
        ArgumentException => "Use 1–64 ASCII letters, digits, underscores, dots or hyphens for the alias.",
        NotSupportedException => "Unsupported capability or generation mode. Check the profile and endpoint details.",
        RpcError rpc => (string?)rpc.Details?["code"] switch
        {
            "aliasInUse" => "Alias already loaded. Choose a different name.",
            "downloadFailed" => "HTTPS request failed. Check the certificate, destination and server availability.",
            "redirectRejected" => "Redirect refused. Review and authorize the final HTTPS URL instead.",
            "downloadTimeout" => "HTTPS request timed out. Check the destination before retrying.",
            "remoteUrlRejected" => "Use a direct HTTPS URL without credentials, query or fragment.",
            "apiNotFound" => "Unknown alias. Load the specification or correct the alias.",
            "schemaNotFound" => "Unknown schema. Browse schemas to check the name.",
            "generationFailed" => "Generation failed. Inspect schema, media and security requirements.",
            "invalidAbbreviation" or "endpointResolutionFailed" => "Check alias, HTTP method, exact route and template.",
            _ => "Request rejected. Check the OpenAPI document, encoding, size and selected options."
        },
        _ => "Operation failed. Check backend status, access and input."
    };
}
