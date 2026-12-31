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
            async Task InspectAsync(string text,string expected,bool commit=false,bool type=false,
                Func<Task>? invalidate=null)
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
                    if (invalidate!=null)
                    {
                        ((IAsyncCompletionSessionOperations)session).SelectCompletionItem(item);
                        await invalidate();
                        await JoinableTaskFactory.SwitchToMainThreadAsync();
                        var before=b.CurrentSnapshot;
                        if (!session.IsDismissed) session.Commit('\t',DisposalToken);
                        Require(b.CurrentSnapshot==before,"stale commit refused "+text);
                    }
                    else if (commit && item.Source.GetType().FullName=="ApiEmmet.VisualStudio.CompletionSource")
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
                Log("automatic at entry="+old);
                await InspectAsync("api:dispatch:get:","fetch_dispatch");
                for (int trial=0;trial<11;trial++)
                    await InspectAsync("api:dispatch:get:","fetch_dispatch");
                auto.SetValue(options,true);
                await InspectAsync("pub","public");
                await InspectAsync("void Test() { int localValue=0; loc","localValue");
                await InspectAsync("void Test() { string s=\"\"; s.Len","Length");
                await InspectAsync("void Test() { System.Console.Wri","WriteLine");
                await InspectAsync("void Test() { System.Str","String");
                await InspectAsync("void Test() { Sys","System");
                await InspectAsync("void Test() { fo","for");
                Set("void Test() { System.Console.WriteLine");
                Key(VSConstants.VSStd2KCmdID.TYPECHAR,'(');
                await Task.Delay(750);
                var signature=services.GetService<Microsoft.VisualStudio.Language.Intellisense.ISignatureHelpBroker>();
                Log("parameter info="+signature.IsSignatureHelpActive(view));
                await Task.Delay(1500);
                Log("parameter info 2250="+signature.IsSignatureHelpActive(view));
                foreach(var help in signature.GetSessions(view)) help.Dismiss();
                dte.ExecuteCommand("Edit.ParameterInfo");
                await Task.Delay(750);
                Log("explicit parameter info="+signature.IsSignatureHelpActive(view));
                foreach(var help in signature.GetSessions(view)) help.Dismiss();
                await InspectAsync("api:get:fe","fetch_dispatch",true);
                await InspectAsync("api:dispatch:dto:","DispatchRecord",true);
                await InspectAsync("api:tr","tree",true);
                await InspectAsync("api:dispatch:GE","GET",true);
                await InspectAsync("api:dispatch:get:fe","fetch_dispatch",true);
                await InspectAsync("api:dispatch:get:fetch_dispatch:csharp-s","csharp-service",true);
                await InspectAsync("api:dispatch:get:fetch_dispatch:csharp-service:","with-dtos",true);
                await InspectAsync("api:dispatch:get:/disp","/dispatches/{tracking_id}",true);
                for (int trial=0;trial<31;trial++)
                    await InspectAsync("api:dispatch:get:","fetch_dispatch",false,true);
                foreach (var prefix in new[]{"// ","/// ","/*\r\n","string s=@\"\r\n","string s=$@\"\r\n",
                    "#if false\r\n","// <auto-generated>\r\n"})
                {
                    Set(prefix+"api:dispatch:get");
                    Key(VSConstants.VSStd2KCmdID.TYPECHAR,':');
                    var blocked=broker.GetSession(view);
                    bool offered=false;
                    if (blocked!=null)
                        blocked.ItemsUpdated+=(_,e)=>offered|=e.Items.Items.Any(i=>
                            i.Source.GetType().FullName=="ApiEmmet.VisualStudio.CompletionSource");
                    await Task.Delay(400);
                    Require(!offered,"no automatic API items in "+prefix.Trim());
                    blocked?.Dismiss();
                }
                // Execute editor commands while a real broker request is pending.
                Set("api");
                Key(VSConstants.VSStd2KCmdID.TYPECHAR,':');
                foreach(char ch in "dispatch:get:fe") Key(VSConstants.VSStd2KCmdID.TYPECHAR,ch);
                Key(VSConstants.VSStd2KCmdID.BACKSPACE);
                await Task.Delay(350);
                Log("rapid="+b.CurrentSnapshot.GetText().Contains("api:dispatch:get:f "));
                if (broker.IsCompletionActive(view)) Key(VSConstants.VSStd2KCmdID.CANCEL);
                await Task.Delay(300);
                Log("escape dismissed="+!broker.IsCompletionActive(view));
                // Start a query, then leave the view during debounce.
                Set("api:dispatch:get");
                Key(VSConstants.VSStd2KCmdID.TYPECHAR,':');
                var previous=broker.GetSession(view);
                var unchanged=b.CurrentSnapshot;
                dte.ItemOperations.OpenFile(Path.Combine(Path.GetDirectoryName(entry),"Other.cs")).Activate();
                await Task.Delay(400);
                Log("switched="+(previous!=null && previous.IsDismissed && Active()!=view && b.CurrentSnapshot==unchanged));
                dte.ItemOperations.OpenFile(entry).Activate();
                await Task.Delay(400);
                Set("api:dispatch:get");
                Key(VSConstants.VSStd2KCmdID.TYPECHAR,':');
                var obsolete=broker.GetSession(view);
                bool late=false;
                if (obsolete!=null)
                    obsolete.ItemsUpdated+=(_,e)=>late|=e.Items.Items.Any(i=>i.Source.GetType().Name=="CompletionSource" &&
                        i.Source.GetType().Namespace=="ApiEmmet.VisualStudio");
                b.Insert(0," ");
                await Task.Delay(350);
                Log("buffer invalidation="+(obsolete!=null && !late));
                obsolete?.Dismiss();
                b.Delete(new Span(0,1));
                var owner=Member(package,"session");
                var catalog=Member(owner,"Current");
                await InspectAsync("api:dispatch:get:","fetch_dispatch",invalidate:()=>
                    (Task)Call(catalog,"ReloadAsync","dispatch",DisposalToken));
                await InspectAsync("api:tree:","dto",invalidate:()=>
                    (Task)Call(catalog,"UnloadAsync","tree",DisposalToken));
                await InspectAsync("api:dispatch:","POST",invalidate:()=>
                    (Task)Call(owner,"RestartAsync"));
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
