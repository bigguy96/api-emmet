using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;

namespace ApiEmmet.VisualStudio.Backend;

internal static class Installation
{
    private const string Executable = "ApiEmmet.Server.exe";

    internal static string Discover(CancellationToken token)
    {
        var assembly = typeof(Installation).Assembly;
        using var inventory = assembly.GetManifestResourceStream("BackendInventory")
            ?? throw new InvalidDataException();
        return Verify(Path.GetDirectoryName(assembly.Location)!, inventory, token);
    }

    internal static string Verify(string root, Stream inventory, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(root) || root.Length < 3 || root[1] != ':' || root[2] != '\\' ||
            !string.Equals(Path.GetFullPath(root), root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException();
        var backend = Path.Combine(root, "backend");
        for (var directory = new DirectoryInfo(backend); directory != null; directory = directory.Parent)
            Check(directory.FullName);
        var expected = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using var reader = new StreamReader(inventory);
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            if (line.Length < 66 || line[64] != ' ') throw new InvalidDataException();
            var name = line.Substring(65);
            if (name.Contains("\\") || name.Contains(":") || name.StartsWith("/", StringComparison.Ordinal) ||
                Array.Exists(name.Split('/'), s => s == "." || s == ".." || s.Length == 0)) throw new InvalidDataException();
            expected.Add(name.Replace('/', '\\'),line.Substring(0,64));
        }
        foreach (var required in new[] { Executable, "coreclr.dll", "ApiEmmet.Server.dll",
            @"Templates\CSharp\manifest.json", @"Templates\CSharp472\manifest.json" })
            if (!expected.ContainsKey(required)) throw new InvalidDataException();

        using var sha = SHA256.Create();
        var directories = new Stack<string>();
        directories.Push(backend);
        while (directories.Count > 0)
        {
            foreach (var path in Directory.EnumerateFileSystemEntries(directories.Pop()))
            {
                token.ThrowIfCancellationRequested();
                if ((Check(path) & FileAttributes.Directory) != 0) { directories.Push(path); continue; }
                var relative = path.Substring(backend.Length + 1);
                if (!expected.TryGetValue(relative, out string hash)) throw new InvalidDataException();
                using var file = File.OpenRead(path);
                var actual = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
                if (!string.Equals(hash,actual,StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
                expected.Remove(relative);
            }
        }
        if (expected.Count != 0) throw new InvalidDataException();
        return Path.Combine(backend, Executable);
    }

    private static FileAttributes Check(string path)
    {
        var attributes = File.GetAttributes(path);
        if ((attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException();
        return attributes;
    }
}
