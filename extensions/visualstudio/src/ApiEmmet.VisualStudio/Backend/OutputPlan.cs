using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ApiEmmet.VisualStudio.Backend;

// Immutable snapshots. No caller-supplied hashes, paths or replacement data at commit.
internal sealed class OutputPlan
{
    private static readonly SemaphoreSlim Writer=new(1,1);
    private static readonly UTF8Encoding Encoding=new(false,true);
    private static readonly Regex Device=new(@"\A(?:CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³])\z",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private readonly Catalog catalog;
    private readonly ProjectContext project;
    private readonly long version;
    private readonly string root,identity;
    private readonly (string Path,string Text)[] files;
    private readonly bool scaffold;
    private int used;
    internal readonly string Review;
    internal readonly bool Conflict;

    private OutputPlan(Catalog catalog,long version,ProjectContext project,string root,
        (string Name,string Code)[] entries,bool scaffold,CancellationToken token)
    {
        catalog.Check(version);
        this.catalog=catalog;
        this.version=version;
        this.project=project;
        this.root=root;
        this.scaffold=scaffold;
        if (entries.Length is 0 or >256 || root.Length>230 || root.Length<4 || root.EndsWith("\\",StringComparison.Ordinal))
            throw new InvalidDataException();
        using var pin=LocalFile.DirectoryLease(root);
        identity=pin.Identity;
        var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        files=new (string,string)[entries.Length];
        var report=new StringBuilder().AppendLine(root);
        if (scaffold && Directory.EnumerateFileSystemEntries(root).Any())
        {
            Conflict=true;
            report.AppendLine("Scaffolding needs an empty folder.");
        }
        int total=0;
        for(int i=0;i<entries.Length;i++)
        {
            token.ThrowIfCancellationRequested();
            var (name,text)=entries[i];
            var parts=name.Split('/');
            if (scaffold ? !ScaffoldName(name) : parts.Length!=1 || !name.EndsWith(".cs",StringComparison.Ordinal))
                throw new InvalidDataException();
            foreach(var part in parts)
                if (!Regex.IsMatch(part,@"\A[\w-][\w.-]{0,127}\z") || part.Contains("..") || part.EndsWith(".",StringComparison.Ordinal) ||
                    Device.IsMatch(part.Split('.')[0])) throw new InvalidDataException();
            var path=Path.Combine(root,name.Replace('/','\\'));
            if (path.Length>=248 || path!=Path.GetFullPath(path) || !paths.Add(path) || string.IsNullOrEmpty(text) ||
                (total+=Encoding.GetByteCount(text))>4*1024*1024) throw new InvalidDataException();
            files[i]=(path,text);
            bool exists=Exists(Path.Combine(root,parts[0]));
            Conflict|=exists;
            report.AppendLine((exists?"CONFLICT  ":"Create  ")+path);
        }
        Review=report.ToString();
    }

    private static bool ScaffoldName(string name) => name is "manifest.json" or "csharp-service.sbn" or
        "csharp-inline.sbn" or "csharp-request.sbn" or "Dto/class.sbn" or "Dto/client.sbn" or
        "Dto/document.sbn" or "Dto/enum.sbn" or "Request/credentials.sbn" or "Request/headers.sbn" or
        "Transfer/request.sbn" or "Transfer/response.sbn" or "Transfer/support.sbn";

    private static bool Exists(string path)
    {
        try { File.GetAttributes(path); return true; }
        catch(FileNotFoundException) { return false; }
    }

    internal static Task<OutputPlan> PrepareAsync(Catalog catalog,long version,ProjectContext project,string root,
        IEnumerable<(string Name,string Code)> files,bool scaffold,CancellationToken token)
    {
        var snapshot=files.Take(257).ToArray();
        return Task.Run(()=>new OutputPlan(catalog,version,project,root,snapshot,scaffold,token),token);
    }

    internal Task<string> ExecuteAsync(bool confirmed,Func<CancellationToken,Task<ProjectContext>> read,CancellationToken token)
    {
        if (!confirmed || Conflict || Interlocked.Exchange(ref used,1)!=0) throw new UnauthorizedAccessException();
        return Task.Run(()=>WriteAsync(read,token));
    }

    private async Task<string> WriteAsync(Func<CancellationToken,Task<ProjectContext>> read,CancellationToken cancel)
    {
        using var scope=CancellationTokenSource.CreateLinkedTokenSource(cancel,catalog.Lifetime);
        var token=scope.Token;
        var status=files.Select(_=>"Unattempted").ToArray();
        var folders=new Dictionary<string,LocalFile>(StringComparer.OrdinalIgnoreCase);
        var report=new StringBuilder();
        int current=0;
        bool acquired=false;
        async Task ValidateAsync()
        {
            token.ThrowIfCancellationRequested();
            if (!project.Matches(await read(token).ConfigureAwait(false))) throw new ChoiceRequired("Project changed.");
            catalog.Check(version);
            token.ThrowIfCancellationRequested();
        }
        try
        {
            acquired=await Writer.WaitAsync(0,token).ConfigureAwait(false);
            if (!acquired) throw new ChoiceRequired("Another output operation is active.");
            await ValidateAsync().ConfigureAwait(false);
            using var pack=scaffold?null:await catalog.PinPackAsync(version,token).ConfigureAwait(false);
            using var pin=LocalFile.DirectoryLease(root,identity);
            if ((scaffold && Directory.EnumerateFileSystemEntries(root).Any()) ||
                files.Any(f=>Exists(Path.Combine(root,f.Path.Substring(root.Length+1).Split('\\')[0]))))
                throw new ChoiceRequired("Destination conflict. No files created.");
            for(;current<files.Length;current++)
            {
                var entry=files[current];
                await ValidateAsync().ConfigureAwait(false);
                using var check=LocalFile.DirectoryLease(root,identity);
                var parent=Path.GetDirectoryName(entry.Path)!;
                if (parent!=root && !folders.ContainsKey(parent))
                {
                    if (!scaffold || !CreateDirectory(parent,IntPtr.Zero)) throw new IOException();
                    report.AppendLine("Created directory "+parent);
                    folders.Add(parent,LocalFile.DirectoryLease(parent));
                }
                using var sub=parent==root ? null : LocalFile.DirectoryLease(parent,folders[parent].Identity);
                var bytes=Encoding.GetBytes(entry.Text);
                token.ThrowIfCancellationRequested();
                catalog.Check(version);
                status[current]="Failed to create";
                using(var stream=new FileStream(entry.Path,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,true))
                {
                    status[current]="Created, possibly partial";
                    // Finish this individual file even when cancellation arrives mid-write.
                    await stream.WriteAsync(bytes,0,bytes.Length,CancellationToken.None).ConfigureAwait(false);
                    await stream.FlushAsync(CancellationToken.None).ConfigureAwait(false);
                }
                status[current]="Created";
            }
        }
        catch(Exception e)
        {
            report.AppendLine(e is ChoiceRequired choice ? choice.Message :
                e is OperationCanceledException ? "Canceled or stale approval." : "Stopped. Check folder identity, permissions, conflicts and disk space.");
        }
        finally
        {
            foreach(var folder in folders.Values) folder.Dispose();
            if (acquired) Writer.Release();
        }
        for(int i=0;i<files.Length;i++) report.AppendLine(status[i]+"  "+files[i].Path);
        return report.ToString();
    }

    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    private static extern bool CreateDirectory(string path,IntPtr security);
}
