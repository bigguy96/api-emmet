using System;
using System.ComponentModel.Design;
using System.Linq;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion.Data;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.ComponentModelHost;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Operations;
using Microsoft.VisualStudio.TextManager.Interop;
using Task = System.Threading.Tasks.Task;

namespace EmmetProbe;

[PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
[ProvideMenuResource("Menus.ctmenu", 1)]
[Guid("446EB850-FB61-427C-B54D-205909F27AEB")]
public sealed class Probe : AsyncPackage
{
    private static readonly Guid Commands = new("0E2BD9B6-2067-42E8-B8D4-F9BEA772FB87");
    private IVsOutputWindowPane pane = null!;
    private IVsTextManager manager = null!;
    private IComponentModel services = null!;
    private CancellationTokenSource? operation;

    protected override async Task InitializeAsync(CancellationToken token, IProgress<ServiceProgressData> progress)
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync(token);
        if (await GetServiceAsync(typeof(IMenuCommandService)) is not OleMenuCommandService menu ||
            await GetServiceAsync(typeof(SVsOutputWindow)) is not IVsOutputWindow output ||
            await GetServiceAsync(typeof(SComponentModel)) is not IComponentModel model ||
            await GetServiceAsync(typeof(SVsTextManager)) is not IVsTextManager text) return;
        services = model;
        manager = text;
        var id = Commands;
        output.CreatePane(ref id, "EmmetProbe", 1, 1);
        output.GetPane(ref id, out pane);
        menu.AddCommand(new MenuCommand((s, e) =>
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            pane.Activate();
            pane.OutputString("EmmetProbe command verified.\n");
            ActivityLog.LogInformation("EmmetProbe", "EmmetProbe command verified.");
            JoinableTaskFactory.RunAsync(InspectCompletionAsync).FileAndForget("EmmetProbe/Completion");
        }, new CommandID(Commands, 0x100)));
        menu.AddCommand(new MenuCommand((s,e) => JoinableTaskFactory.RunAsync(ReplaceAsync).FileAndForget("EmmetProbe/Replace"),
            new CommandID(Commands, 0x101)));
    }

    private IWpfTextView? Active()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (ErrorHandler.Failed(manager.GetActiveView(0, null, out var view)) || view == null) return null;
        return services.GetService<IVsEditorAdaptersFactoryService>().GetWpfTextView(view);
    }

    private async Task InspectCompletionAsync()
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
        var view = Active();
        if (view == null || !view.TextBuffer.ContentType.IsOfType("CSharp")) return;
        var point = view.Caret.Position.BufferPosition;
        var broker = services.GetService<IAsyncCompletionBroker>();
        var trigger = new CompletionTrigger(CompletionTriggerReason.Invoke, point.Snapshot);
        var result = await broker.GetAggregatedCompletionContextAsync(view, trigger, point, DisposalToken);
        var item = result.CompletionContext?.ItemList.FirstOrDefault(x => x.Source is DemoSource);
        var description = item == null ? null :
            await item.Source.GetDescriptionAsync(result.InertSession, item, DisposalToken);
        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
        ActivityLog.LogInformation("EmmetProbe", description as string == "Synthetic EmmetProbe completion"
            ? "Broker returned demo and description" : "No demo in broker results");
    }

    private async Task ReplaceAsync()
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
        operation?.Cancel();
        var view = Active();
        if (view == null || !view.TextBuffer.ContentType.IsOfType("CSharp") || !view.Selection.IsEmpty) return;
        var buffer = view.TextBuffer;
        var snapshot = view.TextSnapshot;
        var point = view.Caret.Position.BufferPosition;
        const string key = "api:demo";
        int start = point.Position - key.Length;
        if (point.Snapshot != snapshot || buffer.CurrentSnapshot != snapshot || start < 0 ||
            snapshot.GetText(start, key.Length) != key || !DemoSource.Boundary(snapshot, start, point.Position)) return;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(DisposalToken);
        operation = cts;
        void Cancel(object sender, EventArgs args) => cts.Cancel();
        view.Closed += Cancel;
        view.LostAggregateFocus += Cancel;
        view.Selection.SelectionChanged += Cancel;
        view.Caret.PositionChanged += Cancel;
        buffer.Changed += Cancel;
        try
        {
            await Task.Delay(500, cts.Token);
            await JoinableTaskFactory.SwitchToMainThreadAsync(cts.Token);
            if (view.IsClosed || Active() != view || view.TextBuffer != buffer || snapshot != buffer.CurrentSnapshot ||
                point != view.Caret.Position.BufferPosition || !view.Selection.IsEmpty || cts.IsCancellationRequested) return;
            if (!services.GetService<ITextUndoHistoryRegistry>().TryGetHistory(buffer, out var history)) return;
            using var transaction = history.CreateTransaction("EmmetProbe");
            using var edit = buffer.CreateEdit();
            if (!edit.Replace(start, key.Length, "/* EmmetProbe */")) return;
            edit.Apply();
            if (!edit.Canceled) transaction.Complete();
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync();
            ActivityLog.LogInformation("EmmetProbe", "Canceled stale edit");
        }
        finally
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync();
            view.Closed -= Cancel;
            view.LostAggregateFocus -= Cancel;
            view.Selection.SelectionChanged -= Cancel;
            view.Caret.PositionChanged -= Cancel;
            buffer.Changed -= Cancel;
            if (operation == cts) operation = null;
        }
    }
}
