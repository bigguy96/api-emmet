using System;
using System.Diagnostics;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading.Tasks;
using ApiEmmet.VisualStudio.Backend;
using Xunit;

namespace ApiEmmet.VisualStudio.Tests;

[Collection("Reviewed output")]
public sealed class InterruptionTests
{
    [Fact]
    public async Task DeniedCreationLeavesExistingFilesAlone()
    {
        using var session = new Session();
        var catalog = await CatalogTests.Start(session);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        var existing = Path.Combine(dir.FullName,"Keep.cs");
        File.WriteAllText(existing,"original");
        var acl = dir.GetAccessControl();
        using var identity = WindowsIdentity.GetCurrent();
        var deny = new FileSystemAccessRule(identity.User!, FileSystemRights.CreateFiles, AccessControlType.Deny);
        try
        {
            var plan = await OutputPlan.PrepareAsync(catalog,catalog.Revision,OutputTests.Project,dir.FullName,
                new[]{("One.cs","one"),("Two.cs","two")},false,default);
            acl.AddAccessRule(deny);
            dir.SetAccessControl(acl);
            var report = await plan.ExecuteAsync(true,OutputTests.Read,default);
            Assert.Contains("Failed to create  " + Path.Combine(dir.FullName,"One.cs"),report);
            Assert.Contains("Unattempted  " + Path.Combine(dir.FullName,"Two.cs"),report);
            Assert.Single(dir.GetFiles());
            Assert.Equal("original",File.ReadAllText(existing));
        }
        finally
        {
            acl.RemoveAccessRuleSpecific(deny);
            dir.SetAccessControl(acl);
            dir.Delete(true);
        }
    }

    [Fact]
    public async Task AbruptOwnerExitBetweenFilesClosesJob()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")));
        var start = new ProcessStartInfo(
            Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -NonInteractive -Command \"[void][Reflection.Assembly]::LoadFrom($env:TEST_DLL); " +
            "[ApiEmmet.VisualStudio.Tests.DisposableOwner]::Run($env:TEST_FOLDER)\"")
        {
            UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true
        };
        start.EnvironmentVariables["TEST_DLL"] = typeof(DisposableOwner).Assembly.Location;
        start.EnvironmentVariables["TEST_FOLDER"] = dir.FullName;
        using var owner = Process.Start(start)!;
        try
        {
            var ready = owner.StandardOutput.ReadLineAsync();
            Assert.Same(ready,await Task.WhenAny(ready,Task.Delay(20000)));
            Assert.True(int.TryParse(await ready,out int pid));
            using var child = Process.GetProcessById(pid);
            Assert.False(child.HasExited);
            owner.Kill();
            Assert.True(owner.WaitForExit(5000));
            Assert.True(child.WaitForExit(5000));
            Assert.Equal("one",File.ReadAllText(Path.Combine(dir.FullName,"One.cs")));
            Assert.Single(dir.GetFiles());
        }
        finally
        {
            if (!owner.HasExited) owner.Kill();
            if (owner.WaitForExit(5000)) dir.Delete(true);
        }
    }
}

// Runs in a disposable Windows PowerShell process, never in the desktop host.
public static class DisposableOwner
{
    public static void Run(string folder) => ExecuteAsync(folder).GetAwaiter().GetResult();

    private static async Task ExecuteAsync(string folder)
    {
        using var session = new Session();
        var catalog = await CatalogTests.Start(session);
        var plan = await OutputPlan.PrepareAsync(catalog,catalog.Revision,OutputTests.Project,folder,
            new[]{("One.cs","one"),("Two.cs","two")},false,default);
        await plan.ExecuteAsync(true,async token =>
        {
            if (File.Exists(Path.Combine(folder,"One.cs")))
            {
                Console.WriteLine(session.ProcessId!.Value);
                await Task.Delay(30000,token);
                throw new TimeoutException();
            }
            return OutputTests.Project;
        },default);
    }
}
