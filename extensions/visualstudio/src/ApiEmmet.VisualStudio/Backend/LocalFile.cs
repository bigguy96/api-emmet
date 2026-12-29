using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ApiEmmet.VisualStudio.Backend;

// Keep the directory chain and selected file pinned until the server has finished
// opening and reading the same path. Deny rename/delete and concurrent file writers.
internal sealed class LocalFile : IDisposable
{
    private readonly Stack<SafeFileHandle> handles = new();
    internal string Identity { get; private set; } = "";

    internal static LocalFile Open(string path, long maxBytes, string? previous)
        => Pin(path,maxBytes,previous,false,false);

    internal static LocalFile DirectoryLease(string path,string? previous=null) => Pin(path,0,previous,true,false);
    internal static LocalFile TemplateLease(string path) => Pin(path,65536,null,false,true);

    private static LocalFile Pin(string path,long maxBytes,string? previous,bool directory,bool template)
    {
        if (path.Length < 4 || path[1] != ':' || path[2] != '\\' || path.IndexOf(':',2) >= 0 ||
            path.Contains("/") || Path.GetFullPath(path) != path ||
            !directory && !template && !Array.Exists(new[]{".json",".yaml",".yml"}, x => path.EndsWith(x,StringComparison.OrdinalIgnoreCase)) ||
            new DriveInfo(path.Substring(0,3)).DriveType != DriveType.Fixed)
            throw new InvalidDataException();

        var pin = new LocalFile();
        try
        {
            var current = path.Substring(0,3);
            foreach (var part in path.Substring(3).Split('\\'))
            {
                if (part.Length == 0 || part.EndsWith(".",StringComparison.Ordinal) ||
                    part.TrimEnd() != part) throw new InvalidDataException();
                current = Path.Combine(current,part);
                bool file = !directory && current == path;
                var handle = CreateFile(current, file ? 0x80000000u : 0x80u,
                    file ? FileShare.Read : FileShare.ReadWrite, IntPtr.Zero, FileMode.Open,
                    0x02000000 | 0x00200000, IntPtr.Zero);
                pin.handles.Push(handle);
                if (handle.IsInvalid || !GetFileInformationByHandle(handle,out var info) ||
                    (info.attributes & FileAttributes.ReparsePoint) != 0 ||
                    file == ((info.attributes & FileAttributes.Directory) != 0)) throw new InvalidDataException();
                if (current != path) continue;
                if (file && (info.high != 0 || info.low > maxBytes || template && info.links!=1)) throw new InvalidDataException();
                pin.Identity = $"{info.volume:X8}-{info.indexHigh:X8}{info.indexLow:X8}-{info.createdHigh:X8}{info.createdLow:X8}";
                if (previous != null && previous != pin.Identity) throw new InvalidDataException();
            }
            return pin;
        }
        catch { pin.Dispose(); throw; }
    }

    public void Dispose()
    {
        while (handles.Count > 0) handles.Pop().Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Info
    {
        internal FileAttributes attributes;
        internal uint createdLow, createdHigh, accessLow, accessHigh, writeLow, writeHigh,
            volume, high, low, links, indexHigh, indexLow;
    }

    [DllImport("kernel32", CharSet=CharSet.Unicode, SetLastError=true)]
    private static extern SafeFileHandle CreateFile(string path,uint access,FileShare share,IntPtr security,
        FileMode mode,uint flags,IntPtr template);
    [DllImport("kernel32", SetLastError=true)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle handle,out Info info);
}
