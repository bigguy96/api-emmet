using System;
using System.Threading;
using ApiEmmet.VisualStudio.Backend;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.ComponentModelHost;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Operations;
using Microsoft.VisualStudio.Text.Projection;
using Microsoft.VisualStudio.TextManager.Interop;

namespace ApiEmmet.VisualStudio;

internal sealed class Editors
{
    private readonly IVsTextManager manager;
    internal readonly IComponentModel Services;
    internal Editors(IVsTextManager manager,IComponentModel services)
    {
        this.manager=manager;
        Services=services;
    }

    internal IWpfTextView? Active()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (ErrorHandler.Failed(manager.GetActiveView(0,null,out var adapter)) || adapter==null) return null;
        var view=Services.GetService<IVsEditorAdaptersFactoryService>().GetWpfTextView(adapter);
        return view!=null && !view.IsClosed && view.TextBuffer.ContentType.IsOfType("CSharp") ? view : null;
    }

    internal EditorTarget? Capture(bool expand,Catalog catalog)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        var view=Active();
        if (view==null || !EditorTarget.Direct(view)) return null;
        var caret=view.Caret.Position.BufferPosition;
        var line=caret.GetContainingLine();
        if (line.Length>16384) return null;
        if (!expand) return view.Selection.IsEmpty ? new EditorTarget(this,view,caret.Position,"",catalog) : null;
        var span=view.Selection.StreamSelectionSpan.SnapshotSpan;
        var match=EditorText.Find(line.GetText(),caret.Position-line.Start.Position,
            span.Start.Position-line.Start.Position,span.Length);
        return match.HasValue ? new EditorTarget(this,view,line.Start.Position+match.Value.Start,match.Value.Text,catalog) : null;
    }
}

internal sealed class EditorTarget : IDisposable, IVsSelectionEvents
{
    private readonly Editors editors;
    private readonly IWpfTextView view;
    private readonly ITextSnapshot snapshot;
    private readonly SnapshotPoint caret,anchor,end;
    private readonly Span span;
    private readonly Catalog catalog;
    private readonly long revision;
    private readonly CancellationTokenSource stale;
    private IVsMonitorSelection? monitor;
    private uint cookie;
    internal string Text { get; }
    internal CancellationToken Token => stale.Token;

    internal static bool Direct(IWpfTextView view) => !view.IsClosed &&
        view.TextBuffer==view.TextDataModel.DocumentBuffer && view.TextBuffer is not IProjectionBufferBase &&
        view.TextSnapshot==view.TextBuffer.CurrentSnapshot && !view.GetMultiSelectionBroker().HasMultipleSelections &&
        view.Selection.Mode==TextSelectionMode.Stream && !view.Caret.InVirtualSpace &&
        !view.Selection.AnchorPoint.IsInVirtualSpace && !view.Selection.ActivePoint.IsInVirtualSpace;

    internal EditorTarget(Editors editors,IWpfTextView view,int start,string text,Catalog catalog)
    {
        this.editors=editors;
        this.view=view;
        this.catalog=catalog;
        revision=catalog.Revision;
        Text=text;
        span=new Span(start,text.Length);
        snapshot=view.TextSnapshot;
        caret=view.Caret.Position.BufferPosition;
        anchor=view.Selection.AnchorPoint.Position;
        end=view.Selection.ActivePoint.Position;
        stale=CancellationTokenSource.CreateLinkedTokenSource(catalog.Lifetime);
        view.Closed+=Invalidate;
        view.Selection.SelectionChanged+=Invalidate;
        view.Caret.PositionChanged+=Invalidate;
        snapshot.TextBuffer.Changed+=Invalidate;
    }

    internal void Watch(IVsMonitorSelection selection)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        ErrorHandler.ThrowOnFailure(selection.AdviseSelectionEvents(this,out cookie));
        monitor=selection;
    }

    private void Invalidate(object sender,EventArgs args) => stale.Cancel();

    internal bool Valid()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        return !Token.IsCancellationRequested && revision==catalog.Revision && editors.Active() is IWpfTextView active &&
            Direct(active) && active.VisualElement.IsVisible &&
            EditorText.SameContext((view,snapshot.TextBuffer,snapshot,caret.Position,anchor.Position,end.Position),
                (active,active.TextBuffer,active.TextSnapshot,active.Caret.Position.BufferPosition.Position,
                    active.Selection.AnchorPoint.Position.Position,active.Selection.ActivePoint.Position.Position)) &&
            snapshot.GetText(span)==Text &&
            !snapshot.TextBuffer.IsReadOnly(span) && !snapshot.TextBuffer.IsReadOnly(span.Start);
    }

    internal bool Insert(string code)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (!Valid() || !editors.Services.GetService<ITextUndoHistoryRegistry>()
            .TryGetHistory(snapshot.TextBuffer,out var history) || history.CurrentTransaction!=null) return false;
        var line=snapshot.GetLineFromPosition(span.Start);
        var newline=line.GetLineBreakText();
        if (newline.Length==0) newline=line.LineNumber==0 ? Environment.NewLine :
            snapshot.GetLineFromLineNumber(line.LineNumber-1).GetLineBreakText();
        var text=EditorText.Format(code,snapshot.GetText(line.Start.Position,span.Start-line.Start.Position),newline);
        using var transaction=history.CreateTransaction("API Emmet");
        using var edit=snapshot.TextBuffer.CreateEdit();
        if (!Valid() || !edit.Replace(span,text) || edit.HasFailedChanges) return false;
        edit.Apply();
        if (edit.Canceled) return false;
        transaction.Complete();
        return true;
    }

    public int OnElementValueChanged(uint element,object oldValue,object newValue)
    {
        if (element==(uint)VSConstants.VSSELELEMID.SEID_DocumentFrame && oldValue!=newValue) stale.Cancel();
        return VSConstants.S_OK;
    }
    public int OnCmdUIContextChanged(uint cookie,int active)=>VSConstants.S_OK;
    public int OnSelectionChanged(IVsHierarchy a,uint b,IVsMultiItemSelect c,ISelectionContainer d,
        IVsHierarchy e,uint f,IVsMultiItemSelect g,ISelectionContainer h)=>VSConstants.S_OK;

    public void Dispose()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        monitor?.UnadviseSelectionEvents(cookie);
        view.Closed-=Invalidate;
        view.Selection.SelectionChanged-=Invalidate;
        view.Caret.PositionChanged-=Invalidate;
        snapshot.TextBuffer.Changed-=Invalidate;
        stale.Cancel();
        stale.Dispose();
    }
}
