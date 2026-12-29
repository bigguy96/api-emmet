using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using ApiEmmet.Core.OpenApi;
using Scriban;

namespace ApiEmmet.Core.Generation;

public sealed record PackManifest(string Id, string DisplayName, string Version, string Description, int ContextVersion,
    string[] Profiles, string[] Modes, string[] Capabilities, string[] Dependencies);
public sealed record TemplatePack(PackManifest Manifest, string Directory)
{
    internal Dictionary<string, Template> Parsed { get; } = new(StringComparer.Ordinal);
    internal Dictionary<string, string> Sources { get; init; } = new(StringComparer.Ordinal);
}
public sealed record PackCatalog(List<TemplatePack> Packs, List<string> Diagnostics);

public static class TemplatePacks
{
    public const int ContextVersion = 1;

    // Only the two installation-owned profiles can reach this cache. Custom roots are always revalidated.
    private static readonly ConcurrentDictionary<string, TemplatePack> Bundled = new(StringComparer.Ordinal);

    public static Task<PackCatalog> ReloadAsync(string[]? directories = null, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        Bundled.Clear();
        return DiscoverAsync(directories, token);
    }
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
        { WriteIndented = true, AllowDuplicateProperties = false };
    private static readonly string[] Files = ["csharp-service.sbn", "csharp-inline.sbn", "csharp-request.sbn",
        "Dto/class.sbn", "Dto/client.sbn", "Dto/document.sbn", "Dto/enum.sbn", "Request/credentials.sbn",
        "Request/headers.sbn", "Transfer/request.sbn", "Transfer/response.sbn", "Transfer/support.sbn"];
    private static readonly Regex Include = new("""\{\{\s*include\s+["']([^"']+)["']\s*\}\}""", RegexOptions.NonBacktracking);

    private static string BuiltIn(string id) => Path.Combine(AppContext.BaseDirectory, "Templates",
        id == GenerationProfiles.Modern ? "CSharp" : "CSharp472");

    public static async Task<PackCatalog> DiscoverAsync(string[]? directories = null, CancellationToken token = default)
    {
        PackCatalog catalog = new([], []);
        if (directories is { Length: > 16 }) { catalog.Diagnostics.Add("Configure at most 16 packs."); return catalog; }
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in GenerationProfiles.All.Select(p => BuiltIn(p.Id)).Concat(directories ?? []))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var pack = await ReadAsync(root, token);
                if (GenerationProfiles.All.Any(p => p.Id.Equals(pack.Manifest.Id, StringComparison.OrdinalIgnoreCase)
                    && BuiltIn(p.Id) != root))
                    throw new InvalidDataException("Duplicate pack identifier. Built-in names are reserved.");
                if (!ids.Add(pack.Manifest.Id)) throw new InvalidDataException($"Duplicate pack identifier '{pack.Manifest.Id}'.");
                catalog.Packs.Add(pack);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or
                ArgumentException or JsonException or NotSupportedException)
            {
                catalog.Diagnostics.Add(OpenApiDiagnosticRedactor.Redact($"{root}/manifest.json: {e.Message}"));
            }
        }
        return catalog;
    }

    internal static async Task<TemplatePack> SelectAsync(GenerationSelection? selection, string mode, CancellationToken token)
    {
        var profile = GenerationProfiles.Resolve(selection);
        var id = selection?.Pack ?? profile.TemplatePack;
        TemplatePack pack;
        if (selection?.Directories is { Length: > 0 })
        {
            var catalog = await DiscoverAsync(selection.Directories, token);
            if (catalog.Diagnostics.Count != 0) throw new InvalidDataException(string.Join("\n", catalog.Diagnostics));
            pack = catalog.Packs.SingleOrDefault(p => p.Manifest.Id == id)
                ?? throw new InvalidDataException("Unknown template pack. Check configured directories.");
        }
        else
        {
            if (id != profile.TemplatePack) throw new InvalidDataException($"Select {profile.TemplatePack} or configure a compatible custom pack directory.");
            token.ThrowIfCancellationRequested();
            if (!Bundled.TryGetValue(id, out var loaded))
            {
                loaded = await ReadAsync(BuiltIn(id), token);
                if (loaded.Manifest.Id != id) throw new InvalidDataException($"Expected bundled pack {id}.");
                Bundled.TryAdd(id, loaded);
            }
            pack = loaded;
        }
        if (!pack.Manifest.Profiles.Contains(profile.Id) || !pack.Manifest.Modes.Contains(mode))
            throw new InvalidDataException($"Pack '{id}' does not support {profile.Id} / {mode}.");
        return pack;
    }

    public static async Task<Dictionary<string, string>> ScaffoldAsync(string id, string? profile = null, CancellationToken token = default,
        string? displayName = null, string? mode = null)
    {
        if (!ValidId(id) || GenerationProfiles.All.Any(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Choose a new pack ID of up to 64 ASCII letters, numbers, underscores or hyphens.");
        var pack = await SelectAsync(new(profile), "service", token);
        if (displayName != null && (string.IsNullOrWhiteSpace(displayName) || displayName.Length > 100 || displayName.Any(char.IsControl)))
            throw new ArgumentException("Choose a short display name.");
        if (mode != null && !pack.Manifest.Modes.Contains(mode)) throw new ArgumentException("Unsupported scaffold mode.");
        var modes = mode switch { null => pack.Manifest.Modes, "dto" or "enum" => ["dto", "enum"], _ => [mode] };
        return new(pack.Sources) { ["manifest.json"] = JsonSerializer.Serialize(pack.Manifest with
            { Id = id, DisplayName = displayName ?? id, Modes = modes }, Json) };
    }

    private static bool ValidId(string? id) => id is { Length: > 0 and <= 64 } && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    private static async Task<TemplatePack> ReadAsync(string directory, CancellationToken token)
    {
        var root = CheckDirectory(directory);
        var manifest = JsonSerializer.Deserialize<PackManifest>(await ReadFileAsync(root, "manifest.json", token), Json);
        if (manifest == null || !ValidId(manifest.Id) || string.IsNullOrWhiteSpace(manifest.DisplayName) ||
            string.IsNullOrWhiteSpace(manifest.Description) || !Version.TryParse(manifest.Version, out _) ||
            manifest.ContextVersion != ContextVersion || manifest.Profiles is not { Length: > 0 } ||
            manifest.Modes is not { Length: > 0 } || manifest.Capabilities == null || manifest.Dependencies == null ||
            manifest.Dependencies.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("Invalid manifest metadata. Require version, profiles, modes, capabilities, dependencies and contextVersion 1.");
        foreach (var id in manifest.Profiles)
        {
            var profile = GenerationProfiles.All.SingleOrDefault(p => p.Id == id);
            if (profile == null || profile.Dependencies.Except(manifest.Dependencies).Any() || manifest.Modes.Except(profile.Modes).Any() || manifest.Capabilities.Except(profile.Capabilities).Any())
                throw new InvalidDataException($"Unsupported profile, mode, capability or missing profile dependency for '{id}'.");
        }
        TemplatePack pack = new(manifest, root);
        var budget = 512 * 1024;
        var stack = new HashSet<string>();
        foreach (var file in Files) await Expand(file);
        return pack;

        async Task<string> Expand(string file)
        {
            token.ThrowIfCancellationRequested();
            if (stack.Count >= 12 || !stack.Add(file)) throw new InvalidDataException($"Circular or deep include: {file}");
            if (pack.Sources.TryGetValue(file, out var existing)) { stack.Remove(file); return existing; }
            if (stack.Count > 1 && !Regex.IsMatch(file, @"\A(?:[A-Za-z0-9_-]+/)*[A-Za-z0-9_-]+\.sbn\z"))
                throw new InvalidDataException($"Unsafe fragment path: {file}");
            var source = await ReadFileAsync(root, file, token);
            if (source.Length > 65536) throw new InvalidDataException($"Template too large: {file}");
            budget -= source.Length;
            if (budget < 0 || pack.Sources.Count >= 64) throw new InvalidDataException("Template pack limit exceeded.");
            var includes = Include.Matches(source);
            if (includes.Count > 64) throw new InvalidDataException($"Too many includes in {file}.");
            foreach (Match match in includes.Cast<Match>().Reverse())
            {
                var fragment = await Expand(match.Groups[1].Value);
                if ((budget -= fragment.Length) < 0) throw new InvalidDataException("Expanded template limit exceeded.");
                source = source.Remove(match.Index, match.Length).Insert(match.Index, fragment);
            }
            var parsed = Parse(source, Path.Combine(root, file));
            if (parsed.HasErrors) throw new InvalidDataException(string.Join("\n", parsed.Messages));
            pack.Parsed.Add(file, parsed);
            stack.Remove(file);
            return pack.Sources[file] = source;
        }
    }

    internal static string CheckDirectory(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathFullyQualified(directory) ||
            directory.Replace('\\', '/').StartsWith("//", StringComparison.Ordinal))
            throw new InvalidDataException("Use an absolute local pack directory.");
        var root = Path.GetFullPath(directory);
        for (var parent = new DirectoryInfo(root); parent != null; parent = parent.Parent)
            if (parent.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException("Missing or linked pack directory.");
        return root;
    }

    internal static async Task<string> ReadFileAsync(string root, string name, CancellationToken token)
    {
        var path = root;
        foreach (var part in name.Split('/'))
        {
            path = Path.Combine(path, part);
            if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException($"Linked template forbidden: {name}");
        }
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, true);
        if (!stream.CanSeek || stream.Length > 65536) throw new InvalidDataException($"Template too large: {name}");
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync(token);
    }

    internal static Template Parse(string source, string path)
    {
        // Limit scripts before parsing. Only data paths, comparisons and bounded control flow are needed.
        int depth = 0;
        for (var i = 0; (i = source.IndexOf("{{", i, StringComparison.Ordinal)) >= 0;)
        {
            int end = source.IndexOf("}}", i + 2, StringComparison.Ordinal);
            if (end < 0) throw new InvalidDataException($"{path}: unterminated template expression.");
            var script = source[(i + 2)..end].Trim('-', '~', ' ', '\r', '\n', '\t');
            if (script.Length > 256 || !SafeScript.IsMatch(script) ||
                (Regex.IsMatch(script, @"^(if|for|capture) ") && ++depth > 32))
                throw new InvalidDataException($"{path}({source.AsSpan(0, i).Count('\n') + 1}): unsupported or unsafe template expression.");
            if (script == "end" && depth > 0) depth--;
            i = end + 2;
        }
        return Template.Parse(source, path, new() { ExpressionDepthLimit = 48 });
    }

    private const string PathToken = @"[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*";
    private const string Atom = "!?" + PathToken + @"(?:\s*(?:==|!=|>|<)\s*(?:""[\w-]*""|\d+|" + PathToken + "))?";
    private static readonly Regex SafeScript = new(@"\A(?:for \w+ in " + PathToken + "|capture " + PathToken +
        @"|\w+ = " + PathToken + "|(?:(?:else )?if )?" + Atom + @"(?: (?:&&|\|\|) " + Atom + @")*)\z", RegexOptions.NonBacktracking);
}
