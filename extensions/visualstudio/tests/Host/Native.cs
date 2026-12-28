// Test driver for the isolated experimental instance only.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion.Data;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Task=System.Threading.Tasks.Task;

namespace EmmetProbe;

public sealed partial class Probe
{
    private async Task NativeAsync()
    {
        try
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
            if (await GetServiceAsync(typeof(EnvDTE.DTE)) is not EnvDTE.DTE dte ||
                await GetServiceAsync(typeof(SVsShell)) is not IVsShell shell ||
                !Environment.CommandLine.Contains("/RootSuffix ApiEmmet13B") ||
                !dte.Solution.FullName.EndsWith(@"\artifacts\Gate\HostTest.sln",StringComparison.OrdinalIgnoreCase)) return;
            string entry=Path.Combine(Path.GetDirectoryName(dte.Solution.FullName),@"App\MvpEditor.cs");
            var id=new Guid("2BBC0FAD-3852-45BA-A71F-866D20C17615");
            ErrorHandler.ThrowOnFailure(shell.IsPackageLoaded(ref id,out var package));
            var access=Member(package,"completion");
            var options=Member(access,"options");
            var auto=options.GetType().GetProperty("Automatic")!;
            bool old=(bool)auto.GetValue(options);
            dte.ItemOperations.OpenFile(entry).Activate();
            await Task.Delay(750);
            var view=Active()!;
            var b=view.TextBuffer;
            var original=b.CurrentSnapshot.GetText();
            const string key="api:dispatch:get:fetch_dispatch:csharp-service";
            if (dte.ActiveDocument.FullName!=entry || !original.Contains(key)) return;
            int start=original.IndexOf(key,StringComparison.Ordinal);
            var broker=services.GetService<IAsyncCompletionBroker>();
            void Set(string text)
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                if (Active()!=view) throw new InvalidOperationException("View changed");
                broker.GetSession(view)?.Dismiss();
                view.Selection.Clear();
                string current=b.CurrentSnapshot.GetText();
                b.Replace(new Span(start,current.Length-original.Length+key.Length),text);
                view.Caret.MoveTo(new SnapshotPoint(b.CurrentSnapshot,start+text.Length));
            }
            void Key(VSConstants.VSStd2KCmdID cmd,char c='\0')
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                if (Active()!=view) throw new InvalidOperationException("View changed");
                ErrorHandler.ThrowOnFailure(manager.GetActiveView(0,null,out var a));
                var input=Marshal.AllocCoTaskMem(24);
                var group=VSConstants.VSStd2K;
                try
                {
                    Marshal.GetNativeVariantForObject((ushort)c,input);
                    ErrorHandler.ThrowOnFailure(((Microsoft.VisualStudio.OLE.Interop.IOleCommandTarget)a)
                        .Exec(ref group,(uint)cmd,0,input,IntPtr.Zero));
                }
                finally { Marshal.FreeCoTaskMem(input); }
            }
            async Task InspectAsync(string text,string expected,bool commit=false,bool type=false)
            {
                await JoinableTaskFactory.SwitchToMainThreadAsync();
                Set(type?text.Substring(0,text.Length-1):text);
                var p=view.Caret.Position.BufferPosition;
                var trigger=new CompletionTrigger(CompletionTriggerReason.Invoke,p.Snapshot);
                var watch=Stopwatch.StartNew();
                if (type) Key(VSConstants.VSStd2KCmdID.TYPECHAR,':');
                var session=type?broker.GetSession(view):broker.TriggerCompletion(view,trigger,p,DisposalToken);
                if (session==null) { Log("NO SESSION "+text); return; }
                var ready=new TaskCompletionSource<ComputedCompletionItems>(TaskCreationOptions.RunContinuationsAsynchronously);
                void OnItems(object sender,ComputedCompletionItemsEventArgs args)
                {
                    if (args.Items.Items.Any(i=>i.DisplayText==expected)) ready.TrySetResult(args.Items);
                }
                session.ItemsUpdated+=OnItems;
                if (!type) session.OpenOrUpdate(trigger,p,DisposalToken);
                await Task.WhenAny(ready.Task,Task.Delay(1550));
                session.ItemsUpdated-=OnItems;
                if (!ready.Task.IsCompleted) Log("MISSING "+text+" dismissed="+session.IsDismissed);
                else
                {
                    var result=await ready.Task;
                    var item=result.Items.First(i=>i.DisplayText==expected);
                    Log("FOUND "+text+" "+expected+" "+item.Source.GetType().FullName+" "+watch.ElapsedMilliseconds+"ms soft="+result.UsesSoftSelection);
                    if (commit && item.Source.GetType().FullName=="ApiEmmet.VisualStudio.CompletionSource")
                    {
                        ((IAsyncCompletionSessionOperations)session).SelectCompletionItem(item);
                        session.Commit('\t',DisposalToken);
                        var want=original.Replace(key,text.Substring(0,text.LastIndexOf(':')+1)+expected);
                        Log("segment "+text+" exact="+(b.CurrentSnapshot.GetText()==want));
                    }
                }
                if (!session.IsDismissed) session.Dismiss();
            }
            try
            {
                auto.SetValue(options,true);
                Log("native started");
                await InspectAsync("api:","dispatch",true);
                await InspectAsync("api:dispatch:","GET",true);
                await InspectAsync("api:dispatch:get:","fetch_dispatch",true);
                await InspectAsync("api:dispatch:get:fetch_dispatch:","csharp-service",true);
                await InspectAsync("api:dispatch:dto:","DispatchRecord",true);
                await InspectAsync("api:dispatch:dto:DispatchRecord:","model",true);
                await InspectAsync("api:","dispatch",false,true);
                await InspectAsync("api:dispatch:get:","fetch_dispatch",false,true);
                await InspectAsync("pub","public");
                await InspectAsync("System.Console.","WriteLine");
                Set("api");
                Key(VSConstants.VSStd2KCmdID.TYPECHAR,':');
                await Task.Delay(15);
                broker.GetSession(view)?.Dismiss();
                await Task.Delay(300);
                Log("dismissed="+!broker.IsCompletionActive(view));
                Set("");
                Key(VSConstants.VSStd2KCmdID.TAB);
                Log("indent="+(b.CurrentSnapshot.Length>original.Length-key.Length));
                Log("NATIVE COMPLETE");
            }
            finally
            {
                auto.SetValue(options,old);
                if (!view.IsClosed && Active()==view) Set(key);
            }
        }
        catch (Exception ex) { Log("NATIVE FAIL "+ex.GetBaseException().Message+" "+ex.StackTrace); }
    }
}
