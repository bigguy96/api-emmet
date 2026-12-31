// Compiled into the disposable EmmetProbe variant only. See completion validation matrix.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Operations;
using Microsoft.VisualStudio.Text.Projection;
using Task=System.Threading.Tasks.Task;

namespace EmmetProbe;

public sealed partial class Probe
{
    private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private static object Member(object value,string name) =>
        value.GetType().GetField(name,Flags)?.GetValue(value) ??
        value.GetType().GetProperty(name,Flags)?.GetValue(value) ?? throw new InvalidOperationException(name);
    private static object Call(object value,string method,params object[] args) =>
        value.GetType().GetMethod(method,Flags)!.Invoke(value,args)!;

    private static void Log(string message) => ActivityLog.LogInformation("EmmetGate",message);
    private static void Require(bool ok,string label)
    {
        if (!ok) throw new InvalidOperationException(label);
        Log("PASS "+label);
    }

    private async Task GateAsync()
    {
        try
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
            if (await GetServiceAsync(typeof(EnvDTE.DTE)) is not EnvDTE.DTE dte) return;
            var file=dte.Solution.FullName;
            if (!file.EndsWith(@"\artifacts\Gate\HostTest.sln",StringComparison.OrdinalIgnoreCase) ||
                !Environment.CommandLine.Contains("/RootSuffix ApiEmmet13B")) return;
            string dir=Path.GetDirectoryName(file);
            var entry=Path.Combine(dir,@"App\MvpEditor.cs");
            var other=Path.Combine(dir,@"App\Other.cs");
            if (await GetServiceAsync(typeof(SVsShell)) is not IVsShell shell) return;
            var id=new Guid("2BBC0FAD-3852-45BA-A71F-866D20C17615");
            ErrorHandler.ThrowOnFailure(shell.IsPackageLoaded(ref id,out var package));
            var editors=Member(package,"editors");
            var session=Member(package,"session");
            var catalog=Member(session,"Current");
            const string key="api:dispatch:get:fetch_dispatch:csharp-service";
            var version=(long)Member(catalog,"Revision");
            var profiles=(Task)Call(catalog,"ProfilesAsync",version,DisposalToken);
            await profiles;
            var profile=((Array)Member(profiles,"Result")).GetValue(0);
            async Task<string> GenerateAsync()
            {
                var request=(Task)Call(catalog,"GenerateAsync",key,profile,null!,false,version,DisposalToken,false,null!);
                await request;
                var files=(System.Collections.IList)Member(Member(request,"Result"),"Files");
                Require(files.Count==1,"single result");
                return (string)Member(files[0],"Item2");
            }
            async Task<IWpfTextView> OpenAsync(string name)
            {
                await JoinableTaskFactory.SwitchToMainThreadAsync();
                dte.ItemOperations.OpenFile(name).Activate();
                await Task.Delay(400);
                Require(dte.ActiveDocument.FullName==name,"active "+Path.GetFileName(name));
                return Active()!;
            }
            Log("gate started");
            var second=await OpenAsync(other);
            var v=await OpenAsync(entry);
            Require(string.Equals(dte.Solution.FindProjectItem(entry)?.ContainingProject?.FullName,
                Path.Combine(dir,@"App\Gate.csproj"),StringComparison.OrdinalIgnoreCase),"C# project membership");
            var b=v.TextBuffer;
            var original=b.CurrentSnapshot.GetText();
            Require(original.Contains(key) && original.Contains("Ω") && original.Contains("\r\n"),"synthetic project");
            int start=original.IndexOf(key,StringComparison.Ordinal);
            IDisposable Capture(IWpfTextView view)
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                view.Selection.Clear();
                view.Caret.MoveTo(new SnapshotPoint(view.TextSnapshot,start+5));
                var target=(IDisposable)Call(editors,"Capture",true,catalog);
                Call(target,"Watch",Member(package,"monitor"));
                Require((bool)Call(target,"Valid"),"valid before delay");
                return target;
            }
            async Task RejectAsync(string label,Func<Task> change)
            {
                await JoinableTaskFactory.SwitchToMainThreadAsync();
                using var target=Capture(v);
                var code=await GenerateAsync();
                await change();
                await Task.Delay(80);
                var before=b.CurrentSnapshot;
                var adjacent=second.TextBuffer.CurrentSnapshot;
                Require(!(bool)Call(target,"Insert",code) && b.CurrentSnapshot==before &&
                    second.TextBuffer.CurrentSnapshot==adjacent,label);
            }
            await RejectAsync("caret",()=> { v.Caret.MoveTo(new SnapshotPoint(v.TextSnapshot,0));return Task.CompletedTask; });
            await RejectAsync("selection",()=> { v.Selection.Select(new SnapshotSpan(v.TextSnapshot,start,7),false);return Task.CompletedTask; });
            var selected=new SnapshotSpan(v.TextSnapshot,start,key.Length);
            v.Selection.Select(selected,false);
            using (var forward=(IDisposable)Call(editors,"Capture",true,catalog))
            {
                Require((bool)Call(forward,"Valid"),"forward selection");
                var code=await GenerateAsync();
                v.Selection.Select(selected,true);
                Require(!(bool)Call(forward,"Insert",code) && b.CurrentSnapshot==selected.Snapshot,"selection reversal");
            }
            await RejectAsync("buffer",()=> { b.Insert(b.CurrentSnapshot.Length," "); return Task.CompletedTask; });
            b.Delete(new Span(original.Length,1));
            using(var ro=b.CreateReadOnlyRegionEdit())
            {
                var region=ro.CreateReadOnlyRegion(new Span(start,5));
                ro.Apply();
                try
                {
                    using var target=(IDisposable)Call(editors,"Capture",true,catalog);
                    Require(target==null || !(bool)Call(target,"Valid"),"read-only");
                }
                finally { using var remove=b.CreateReadOnlyRegionEdit(); remove.RemoveReadOnlyRegion(region); remove.Apply(); }
            }
            var broker=v.GetMultiSelectionBroker();
            broker.AddSelection(new Selection(new VirtualSnapshotPoint(v.TextSnapshot,0)));
            Require(broker.HasMultipleSelections && Call(editors,"Capture",true,catalog)==null,"multi-selection");
            broker.ClearSecondarySelections();
            var opt=DefaultTextViewOptions.UseVirtualSpaceId;
            var old=v.Options.GetOptionValue(opt);
            try
            {
                v.Options.SetOptionValue(opt,true);
                v.Caret.MoveTo(new VirtualSnapshotPoint(v.TextSnapshot.GetLineFromLineNumber(2).End,3));
                Require(v.Caret.InVirtualSpace && Call(editors,"Capture",false,catalog)==null,"virtual space");
            }
            finally { v.Options.SetOptionValue(opt,old); }
            var factory=services.GetService<ITextEditorFactoryService>();
            var projection=services.GetService<IProjectionBufferFactoryService>().CreateProjectionBuffer(null,
                new object[]{b.CurrentSnapshot.CreateTrackingSpan(0,original.Length,SpanTrackingMode.EdgeExclusive)},ProjectionBufferOptions.None);
            var projected=factory.CreateTextView(projection);
            var direct=editors.GetType().Assembly.GetType("ApiEmmet.VisualStudio.EditorTarget")!
                .GetMethod("Direct",BindingFlags.Static|BindingFlags.NonPublic)!;
            Require(!(bool)direct.Invoke(null,new object[]{projected}),"projection");
            projected.Close();
            var alternate=factory.CreateTextView(b);
            Require(alternate!=v && alternate.TextBuffer==b,"two views");
            await RejectAsync("second document",async ()=> { await OpenAsync(other); });
            alternate.Close();
            v=await OpenAsync(entry);
            async Task RoundTripAsync(IWpfTextView view,string label)
            {
                await JoinableTaskFactory.SwitchToMainThreadAsync();
                using var target=Capture(view);
                var source=await GenerateAsync();
                Require((bool)Call(target,"Insert",source),label+" insert");
                string output=view.TextSnapshot.GetText();
                Require(output.StartsWith(original.Substring(0,start),StringComparison.Ordinal) &&
                    output.EndsWith(original.Substring(start+key.Length),StringComparison.Ordinal) &&
                    output.Contains("HttpClient") && !output.Replace("\r\n","").Contains("\n"),label+" span");
                services.GetService<ITextUndoHistoryRegistry>().GetHistory(view.TextBuffer).Undo(1);
                Require(view.TextSnapshot.GetText()==original,label+" exact undo");
            }
            await RoundTripAsync(v,"project");
            await RejectAsync("catalog reload",()=>(Task)Call(catalog,"ReloadAsync","dispatch",DisposalToken));
            version=(long)Member(catalog,"Revision");
            await RejectAsync("profile change",()=>
            {
                Call(catalog,"Configure",version,"csharp-net472",null!);
                return Task.CompletedTask;
            });
            Call(catalog,"Configure",Member(catalog,"Revision"),null!,null!);
            version=(long)Member(catalog,"Revision");
            Require(b.CurrentSnapshot.GetText()==original,"unchanged before close");
            await RejectAsync("closed",async ()=>
            {
                await JoinableTaskFactory.SwitchToMainThreadAsync();
                if (dte.ActiveDocument.FullName!=entry) throw new InvalidOperationException();
                dte.ActiveDocument.Close(EnvDTE.vsSaveChanges.vsSaveChangesNo);
                await Task.Delay(400);
                Require(v.IsClosed,"closed view");
            });
            var untitled=dte.ItemOperations.NewFile(@"General\Text File","UntitledGate.cs");
            await Task.Delay(500);
            if (Active()==null)
            {
                ErrorHandler.ThrowOnFailure(manager.GetActiveView(0,null,out var adapter));
                var text=services.GetService<Microsoft.VisualStudio.Editor.IVsEditorAdaptersFactoryService>().GetWpfTextView(adapter);
                Require(text!=null && text.TextSnapshot.Length==0 && dte.ActiveDocument.Name=="UntitledGate.cs","blank text view");
                text!.TextBuffer.ChangeContentType(b.ContentType,null);
            }
            var blank=Active()!;
            Require(blank!=null && blank.TextSnapshot.Length==0,"untitled C#");
            blank!.TextBuffer.Insert(0,original);
            await RoundTripAsync(blank,"untitled");
            var lf=original.Replace("\r\n","\n").Replace("    "+key,"\t"+key+"  ");
            blank.TextBuffer.Replace(new Span(0,original.Length),lf);
            start=lf.IndexOf(key,StringComparison.Ordinal);
            using (var target=Capture(blank))
            {
                var code=await GenerateAsync();
                Require((bool)Call(target,"Insert",code),"LF insert");
                var text=blank.TextSnapshot.GetText();
                Require(!text.Contains("\r") && text.StartsWith(lf.Substring(0,start),StringComparison.Ordinal)
                    && text.EndsWith(lf.Substring(start+key.Length),StringComparison.Ordinal),"LF tabs and spaces");
                services.GetService<ITextUndoHistoryRegistry>().GetHistory(blank.TextBuffer).Undo(1);
                Require(blank.TextSnapshot.GetText()==lf,"LF exact undo");
            }
            start=original.IndexOf(key,StringComparison.Ordinal);
            Require(!dte.ActiveDocument.Saved && dte.ActiveWindow==untitled,"unsaved");
            untitled.Close(EnvDTE.vsSaveChanges.vsSaveChangesNo);
            v=await OpenAsync(entry);
            b=v.TextBuffer;
            if (dte.Documents.Count>2) throw new InvalidOperationException("extra docs");
            if (dte.ActiveDocument.Name!="MvpEditor.cs") return;
            string held=await GenerateAsync();
            await RejectAsync("restart",async ()=>await (Task)Call(session,"RestartAsync"));
            catalog=Member(session,"Current");
            using (var switched=Capture(v))
            {
                await JoinableTaskFactory.SwitchToMainThreadAsync();
                dte.Solution.Close(false);
                dte.Solution.Open(Path.Combine(dir,"Switch.sln"));
                await Task.Delay(600);
                Require(!(bool)Call(switched,"Insert",held) && (string)Member(session,"Status")=="Disabled","switch revoked grant");
            }
            Log("GATE COMPLETE");
        }
        catch(Exception e) { Log("FAIL "+e.GetBaseException().GetType().Name+" "+e.GetBaseException().Message+" "+e.StackTrace); }
    }
}
