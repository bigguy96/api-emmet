using System.Xml;
using System.Xml.Linq;

namespace ApiEmmet.Core.Generation;

public sealed record GenerationSelection(string? Profile = null, string? Pack = null, string[]? Directories = null,
    string? Serializer = null, Dictionary<string, string>? Options = null);

public sealed record GenerationProfile(string Id, string DisplayName, string TargetFramework, string LanguageVersion,
    string Serializer, string TemplatePack, string[] Modes, string[] Capabilities, string[] Namespaces,
    string[] References, string[] Dependencies, Dictionary<string, string> TypeMappings);

public static class GenerationProfiles
{
    public const string Modern = "csharp-net10";
    public const string Legacy = "csharp-net472";
    public static IReadOnlyList<GenerationProfile> All { get; } = [Create(false), Create(true)];

    private static GenerationProfile Create(bool legacy)
    {
        var id = legacy ? Legacy : Modern;
        var serializer = legacy ? "Newtonsoft.Json" : "System.Text.Json";
        return new(id, legacy ? "C# / .NET Framework 4.7.2" : "C# / .NET 10", legacy ? "net472" : "net10.0",
            legacy ? "7.3" : "14", serializer, id, ["inline", "service", "dto", "enum"],
            ["json", "headers", "authentication", "multipart", "binary", "form", "text", "streaming"],
            ["System", "System.Net.Http", "System.Threading.Tasks", serializer],
            legacy ? ["mscorlib", "System", "System.Core", "System.Net.Http", "System.Xml"] : ["Microsoft.NETCore.App"],
            legacy ? ["Newtonsoft.Json 13.0.4"] : [],
            new() { ["date"] = legacy ? "string" : "global::System.DateOnly",
                ["time"] = legacy ? "string" : "global::System.TimeOnly",
                ["date-time"] = "global::System.DateTimeOffset",
                ["json"] = legacy ? "global::Newtonsoft.Json.Linq.JToken" : "global::System.Text.Json.JsonElement" });
    }

    public static GenerationProfile Resolve(GenerationSelection? selection)
    {
        if (selection?.Options is { } options && (options.Count > 64 ||
            options.Any(pair => pair.Key.Length > 64 || pair.Value is not { Length: <= 4096 })))
            throw new ArgumentException("Use at most 64 non-secret template options with short names and values.");
        var profile = All.SingleOrDefault(p => p.Id == (selection?.Profile ?? Modern))
            ?? throw new ArgumentException("Unknown generation profile. Select csharp-net10 or csharp-net472.");
        if (selection?.Serializer is { } serializer && profile.Serializer != serializer)
            throw new ArgumentException($"Select {profile.Serializer} for {profile.Id} or change the profile.");
        return profile;
    }

    // Read literal metadata only. Imported properties and conditional evaluation require developer selection.
    public static Detection Detect(IEnumerable<string> projects)
    {
        var ids = new HashSet<string>();
        var warnings = new List<string>();
        foreach (var xml in projects)
        {
            try
            {
                using var reader = XmlReader.Create(new StringReader(xml), new()
                    { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 524288 });
                var root = XElement.Load(reader);
                var properties = root.Elements().Where(e => e.Name.LocalName == "PropertyGroup")
                    .SelectMany(g => g.Elements()).Where(e => e.Name.LocalName is "TargetFramework"
                        or "TargetFrameworks" or "TargetFrameworkVersion" or "LangVersion").ToArray();
                if (properties.Any(p => p.Attribute("Condition") != null || p.Parent!.Attribute("Condition") != null))
                    warnings.Add("Conditional project properties need manual confirmation.");
                var languages = properties.Where(p => p.Name.LocalName == "LangVersion").Select(p => p.Value.Trim()).ToArray();
                var targets = properties.Where(p => p.Name.LocalName != "LangVersion")
                    .SelectMany(p => p.Value.Split(';', StringSplitOptions.TrimEntries)).ToArray();
                if (targets.Length == 0) warnings.Add("No literal target framework found.");
                foreach (var target in targets)
                {
                    var tfm = target.Equals("v4.7.2", StringComparison.OrdinalIgnoreCase) ? "net472" : target.Split('-')[0];
                    var profile = All.SingleOrDefault(p => p.TargetFramework.Equals(tfm, StringComparison.OrdinalIgnoreCase));
                    if (profile == null) { warnings.Add("Unsupported or unresolved framework. Select a profile manually."); continue; }
                    ids.Add(profile.Id);
                    if (languages.Any(l => l is not ("latest" or "preview" or "default" or "latestMajor") &&
                        (!Version.TryParse(l.Contains('.') ? l : l + ".0", out var version) ||
                        version < new Version(profile.Id == Legacy ? "7.3" : "12.0"))))
                        warnings.Add($"Check LangVersion for {profile.Id} before generating.");
                }
            }
            catch (XmlException) { warnings.Add("Cannot safely parse project metadata."); }
        }
        return new(ids.Count == 1 && warnings.Count == 0 ? ids.Single() : null, ids.Order().ToArray(), warnings.Distinct().ToArray());
    }
}

public sealed record Detection(string? Suggested, string[] Candidates, string[] Diagnostics);
