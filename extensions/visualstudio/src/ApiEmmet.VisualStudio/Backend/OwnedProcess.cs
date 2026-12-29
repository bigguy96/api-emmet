using System;
using System.ComponentModel;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace ApiEmmet.VisualStudio.Backend;

// Windows 10+ job-list process creation. The child cannot run before containment.
// Only the three child pipe ends are inherited. The job handle stays in the parent.
internal sealed class OwnedProcess : IDisposable
{
    private readonly SafeFileHandle job = CreateJobObject(IntPtr.Zero, null);
    private readonly AnonymousPipeServerStream stdin = new(PipeDirection.Out, HandleInheritability.Inheritable);
    private readonly AnonymousPipeServerStream stdout = new(PipeDirection.In, HandleInheritability.Inheritable);
    private readonly AnonymousPipeServerStream stderr = new(PipeDirection.In, HandleInheritability.Inheritable);
    private SafeFileHandle? process;
    private int disposed;
    internal RpcClient Client { get; private set; } = null!;
    internal int Id { get; private set; }
    private OwnedProcess() { }

    internal static OwnedProcess Start(CancellationToken token,bool remote=false)
    {
        string exe = Installation.Discover(token);
        var owner = new OwnedProcess();
        try
        {
            token.ThrowIfCancellationRequested();
            owner.Launch(exe,remote);
            owner.stdin.DisposeLocalCopyOfClientHandle();
            owner.stdout.DisposeLocalCopyOfClientHandle();
            owner.stderr.DisposeLocalCopyOfClientHandle();
            owner.Client = new RpcClient(owner.stdout, owner.stdin);
            _ = Task.Run(owner.DiscardErrorsAsync);
            return owner;
        }
        catch { owner.Dispose(); throw; }
    }

    private async Task DiscardErrorsAsync()
    {
        try
        {
            var buffer = new byte[4096];
            while (await stderr.ReadAsync(buffer,0,buffer.Length).ConfigureAwait(false) > 0) { }
        }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
    }

    private void Launch(string exe,bool remote)
    {
        if (IntPtr.Size != 8 || job.IsInvalid) throw new InvalidOperationException();
        // JOBOBJECT_EXTENDED_LIMIT_INFORMATION on amd64, BasicLimitInformation.LimitFlags.
        const int size = 144;
        var limits = new byte[size];
        BitConverter.GetBytes(0x2000).CopyTo(limits,16); // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        Check(SetInformationJobObject(job,9,limits,size));
        IntPtr bytes = IntPtr.Zero;
        InitializeProcThreadAttributeList(IntPtr.Zero,2,0,ref bytes);
        if (bytes == IntPtr.Zero) throw new Win32Exception();
        var list = Marshal.AllocHGlobal(bytes);
        var handles = Marshal.AllocHGlobal(4 * IntPtr.Size);
        bool initialized = false;
        try
        {
            Check(InitializeProcThreadAttributeList(list,2,0,ref bytes));
            initialized = true;
            var start = new Startup
            {
                size = Marshal.SizeOf<Startup>(), flags = 0x100, attributes = list,
                input = stdin.ClientSafePipeHandle.DangerousGetHandle(),
                output = stdout.ClientSafePipeHandle.DangerousGetHandle(),
                error = stderr.ClientSafePipeHandle.DangerousGetHandle()
            };
            Marshal.Copy(new[] { start.input, start.output, start.error, job.DangerousGetHandle() },0,handles,4);
            Check(UpdateProcThreadAttribute(list,0,(IntPtr)0x20002,handles,(IntPtr)(3 * IntPtr.Size),IntPtr.Zero,IntPtr.Zero));
            Check(UpdateProcThreadAttribute(list,0,(IntPtr)0x2000D,IntPtr.Add(handles,3*IntPtr.Size),(IntPtr)IntPtr.Size,IntPtr.Zero,IntPtr.Zero));

            string system = Environment.SystemDirectory;
            string temp = Path.GetTempPath();
            string environment = $"DOTNET_EnableDiagnostics=0\0PATH={system}\0SystemRoot={Path.GetDirectoryName(system)}\0TEMP={temp}\0TMP={temp}\0\0";
            var block = Marshal.StringToHGlobalUni(environment);
            try
            {
                // CREATE_NO_WINDOW | EXTENDED_STARTUPINFO_PRESENT | CREATE_UNICODE_ENVIRONMENT
                Check(CreateProcess(exe,new StringBuilder("\"" + exe + "\""+(remote?" --allow-remote":"")),IntPtr.Zero,IntPtr.Zero,true,
                    0x08080400,block,Path.GetDirectoryName(exe)!,ref start,out var info));
                using var thread = new SafeFileHandle(info.thread,true);
                process = new SafeFileHandle(info.process,true);
                Id = info.pid;
            }
            finally { Marshal.FreeHGlobal(block); }
        }
        finally
        {
            if (initialized) DeleteProcThreadAttributeList(list);
            Marshal.FreeHGlobal(handles);
            Marshal.FreeHGlobal(list);
            GC.KeepAlive(this);
        }
    }

    internal Task<bool> WaitForCleanExitAsync(int millis) => Task.Run(() =>
        WaitForSingleObject(process!, millis) == 0 && GetExitCodeProcess(process!, out int code) && code == 0);

    [DllImport("kernel32")]
    private static extern int WaitForSingleObject(SafeFileHandle handle, int milliseconds);
    [DllImport("kernel32")]
    private static extern bool GetExitCodeProcess(SafeFileHandle handle, out int code);

    internal async Task<bool> StopAsync()
    {
        try
        {
            var result = await Client.CallAsync("shutdown",timeoutMs:2000).ConfigureAwait(false);
            return (bool?)result["shuttingDown"] == true &&
                await WaitForCleanExitAsync(750).ConfigureAwait(false);
        }
        catch (Exception) { return false; }
        finally { Dispose(); }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed,1) != 0) return;
        job.Dispose();
        Client?.Dispose();
        stdin.Dispose();
        stdout.Dispose();
        stderr.Dispose();
        process?.Dispose();
    }

    private static void Check(bool success) { if (!success) throw new Win32Exception(Marshal.GetLastWin32Error()); }

    [StructLayout(LayoutKind.Sequential)]
    private struct Startup
    {
        public int size;
        public IntPtr reserved, desktop, title;
        public int x,y,width,height,columns,rows,fill,flags;
        public short show, count;
        public IntPtr data, input, output, error, attributes;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInfo { public IntPtr process, thread; public int pid, tid; }

    [DllImport("kernel32", SetLastError=true, CharSet=CharSet.Unicode)]
    private static extern SafeFileHandle CreateJobObject(IntPtr security, string? name);
    [DllImport("kernel32", SetLastError=true)]
    private static extern bool SetInformationJobObject(SafeFileHandle job, int type, byte[] data, int size);
    [DllImport("kernel32", SetLastError=true)]
    private static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref IntPtr bytes);
    [DllImport("kernel32", SetLastError=true)]
    private static extern bool UpdateProcThreadAttribute(IntPtr list,int flags,IntPtr key,IntPtr value,IntPtr size,IntPtr prev,IntPtr returned);
    [DllImport("kernel32")]
    private static extern void DeleteProcThreadAttributeList(IntPtr list);
    [DllImport("kernel32", SetLastError=true, CharSet=CharSet.Unicode)]
    private static extern bool CreateProcess(string app,StringBuilder command,IntPtr processSecurity,IntPtr threadSecurity,
        bool inherit,int flags,IntPtr environment,string cwd,ref Startup startup,out ProcessInfo info);
}
