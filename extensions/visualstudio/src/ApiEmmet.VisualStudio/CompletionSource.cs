using System;
using System.Collections.Immutable;
using System.ComponentModel;
using System.ComponentModel.Composition;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using ApiEmmet.VisualStudio.Backend;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion.Data;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Imaging;
using Microsoft.VisualStudio.Core.Imaging;
using Microsoft.VisualStudio.Text.Adornments;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Utilities;

namespace ApiEmmet.VisualStudio;

[Guid("152112CC-85FD-4FBF-9643-C870E5109116")]
public sealed class CompletionOptions : DialogPage
{
    [System.ComponentModel.DisplayName("Enable API Emmet completion"),DefaultValue(true)]
    public bool Enabled { get; set; }=true;

    [System.ComponentModel.DisplayName("Automatically suggest after api: and separators"),DefaultValue(false)]
    public bool Automatic { get; set; }
}

// Only the initialized shell package can supply a session. MEF discovery is passive.
[Export,PartCreationPolicy(CreationPolicy.Shared)]
internal sealed class CompletionAccess
{
    private Session? session;
    private CompletionOptions? options;
    internal void Attach(Session owner,CompletionOptions settings) { session=owner; options=settings; }
    internal void Detach() { session=null; options=null; }
    internal Catalog? Current => options?.Enabled==true && session?.Current is { Count: >0, CanGenerate:true } c ? c : null;
    internal bool Automatic => options?.Automatic==true;
}

[Export(typeof(IAsyncCompletionSourceProvider))]
[Name("API Emmet")]
[ContentType("CSharp")]
[TextViewRole(PredefinedTextViewRoles.Editable)]
internal sealed class CompletionProvider : IAsyncCompletionSourceProvider
{
    [Import] internal CompletionAccess Access { get; set; }=null!;
    [Import] internal ITextDocumentFactoryService Documents { get; set; }=null!;
    public IAsyncCompletionSource GetOrCreate(ITextView view) =>
        view.Properties.GetOrCreateSingletonProperty(()=>new CompletionSource(view,Access,Documents));
}

internal sealed class CompletionSource : IAsyncCompletionSource
{
    private readonly ITextView view;
    private readonly CompletionAccess access;
    private readonly ITextDocumentFactoryService documents;
    private Request? pending;
    private long sequence;
    private CancellationTokenSource? active;
    private static readonly object Key=new();

    private sealed class Request
    {
        internal readonly Prefix Prefix;
        internal readonly Catalog Catalog;
        internal readonly long Revision;
        internal readonly SnapshotPoint Point;
        internal readonly long Sequence;
        internal Request(Prefix prefix,Catalog catalog,SnapshotPoint point,long sequence)
        {
            Prefix=prefix;
            Catalog=catalog;
            Revision=catalog.Revision;
            Point=point;
            Sequence=sequence;
        }
    }

    private sealed class Item
    {
        internal readonly Request Request;
        internal readonly Suggestion Suggestion;
        internal Item(Request request,Suggestion suggestion) { Request=request; Suggestion=suggestion; }
    }

    internal CompletionSource(ITextView view,CompletionAccess access,ITextDocumentFactoryService documents)
    {
        this.view=view;
        this.access=access;
        this.documents=documents;
        view.Closed+=Invalidate;
        view.LostAggregateFocus+=Invalidate;
    }

    private void Invalidate(object sender,EventArgs e)
    {
        ++sequence;
        pending=null;
        active?.Cancel();
    }

    internal static Prefix? Candidate(ITextView view,SnapshotPoint point)
    {
        if (view is not IWpfTextView wpf || view.IsClosed || point.Snapshot!=view.TextSnapshot ||
            point.Snapshot.Length>Prefix.MaxDocument || !view.Selection.IsEmpty ||
            view.Caret.Position.BufferPosition!=point || !EditorTarget.Direct(wpf)) return null;
        var line=point.GetContainingLine();
        if (line.Length>1024) return null;
        var prefix=Prefix.Parse(line.GetText(),point.Position-line.Start.Position,line.Start.Position);
        return prefix==null || view.TextBuffer.IsReadOnly(point.Position) ||
            view.TextBuffer.IsReadOnly(Span.FromBounds(prefix.Start,point.Position)) ? null : prefix;
    }

    public CompletionStartData InitializeCompletion(CompletionTrigger trigger,SnapshotPoint point,CancellationToken token)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        var none=CompletionStartData.DoesNotParticipateInCompletion;
        if (token.IsCancellationRequested || access.Current is not Catalog catalog ||
            trigger.Reason is not (CompletionTriggerReason.Invoke or CompletionTriggerReason.InvokeAndCommitIfUnique or
                CompletionTriggerReason.InvokeMatchingType) &&
            (!access.Automatic || trigger.Reason is not (CompletionTriggerReason.Insertion or CompletionTriggerReason.Backspace or
                CompletionTriggerReason.Deletion))) return none;
        var prefix=Candidate(view,point);
        if (prefix==null) return none;
        if (documents.TryGetTextDocument(view.TextBuffer,out var doc) &&
            new[]{".g.cs",".g.i.cs",".designer.cs",".generated.cs"}.Any(x=>doc.FilePath.EndsWith(x,StringComparison.OrdinalIgnoreCase)))
            return none;
        active?.Cancel();
        pending=new Request(prefix,catalog,point,++sequence);
        return new CompletionStartData(CompletionParticipation.ProvidesItems,
            new SnapshotSpan(point.Snapshot,prefix.SegmentStart,prefix.Segment.Length));
    }

    public async Task<CompletionContext> GetCompletionContextAsync(IAsyncCompletionSession session,CompletionTrigger trigger,
        SnapshotPoint point,SnapshotSpan span,CancellationToken token)
    {
        try
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(token);
            var request=pending;
            if (request==null || request.Point!=point) return CompletionContext.Empty;
            // Only the broker's items should retain the snapshot once the query begins.
            pending=null;
            if (!Matches(session,request,span)) return CompletionContext.Empty;
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token,request.Catalog.Lifetime);
            timeout.CancelAfter(1800);
            active=timeout;
            void Cancel(object sender,EventArgs e) => timeout.Cancel();
            session.Dismissed+=Cancel;
            view.TextBuffer.Changed+=Cancel;
            view.Selection.SelectionChanged+=Cancel;
            view.Caret.PositionChanged+=Cancel;
            try
            {
                var suggestions=await FetchAsync(request,timeout.Token);
                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(timeout.Token);
                if (sequence!=request.Sequence || !Matches(session,request,span)) return CompletionContext.Empty;
                var items=ImmutableArray.CreateBuilder<CompletionItem>();
                foreach(var value in suggestions)
                {
                    var icon=new ImageElement(new ImageId(KnownImageIds.ImageCatalogGuid,
                        value.Kind is "Schema" or "DTO" ? KnownImageIds.ClassPublic : KnownImageIds.MethodPublic));
                    var item=new CompletionItem(value.Value,this,icon,ImmutableArray<CompletionFilter>.Empty,
                        "API Emmet · "+value.Kind);
                    item.Properties.AddProperty(Key,new Item(request,value));
                    items.Add(item);
                }
                return items.Count==0 ? CompletionContext.Empty :
                    new CompletionContext(items.ToImmutable(),null,InitialSelectionHint.SoftSelection);
            }
            finally
            {
                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                session.Dismissed-=Cancel;
                view.TextBuffer.Changed-=Cancel;
                view.Selection.SelectionChanged-=Cancel;
                view.Caret.PositionChanged-=Cancel;
                if (active==timeout) active=null;
            }
        }
        catch (Exception) { return CompletionContext.Empty; } // Typing must remain usable during disconnect.
    }

    private static async Task<Suggestion[]> FetchAsync(Request request,CancellationToken token)
    {
        // Debounce before taking text from the immutable snapshot or invoking Roslyn.
        await Task.Delay(45,token).ConfigureAwait(false);
        if (!request.Prefix.IsCode(request.Point.Snapshot.GetText(),token)) return Array.Empty<Suggestion>();
        return await request.Catalog.SuggestAsync(request.Prefix,request.Revision,token).ConfigureAwait(false);
    }

    private bool Matches(IAsyncCompletionSession session,Request request,SnapshotSpan span) =>
        session.TextView==view && !session.IsDismissed && access.Current==request.Catalog &&
        request.Revision==request.Catalog.Revision && !request.Catalog.Lifetime.IsCancellationRequested &&
        Candidate(view,request.Point)?.Text==request.Prefix.Text && span.Snapshot==request.Point.Snapshot &&
        span.Start.Position==request.Prefix.SegmentStart && span.End==request.Point;

    internal bool CanCommit(IAsyncCompletionSession session,ITextBuffer buffer,CompletionItem item)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (view.IsClosed || session.TextView!=view || session.IsDismissed || buffer!=view.TextBuffer ||
            !item.Properties.TryGetProperty(Key,out Item data)) return false;
        var request=data.Request;
        var point=view.Caret.Position.BufferPosition;
        var prefix=Candidate(view,point);
        if (prefix==null || request.Catalog!=access.Current || request.Revision!=request.Catalog.Revision ||
            request.Catalog.Lifetime.IsCancellationRequested || request.Sequence!=sequence ||
            item.InsertText!=data.Suggestion.Value || !item.InsertText.StartsWith(prefix.Segment,StringComparison.OrdinalIgnoreCase) ||
            prefix.SegmentStart!=request.Prefix.SegmentStart || prefix.Start!=request.Prefix.Start) return false;
        var span=session.ApplicableToSpan.GetSpan(view.TextSnapshot);
        if (span.Start.Position!=prefix.SegmentStart || span.End!=point) return false;

        // Native filtering may extend or shorten only the end of this very segment.
        // Reject edits anywhere else, even when the current prefix looks identical.
        var version=request.Point.Snapshot.Version;
        int end=request.Point.Position;
        for(int steps=0;version!=point.Snapshot.Version;steps++)
        {
            if (steps>=160 || version.Next==null || version.Changes.Count!=1) return false;
            var delta=version.Changes[0];
            if (delta.OldEnd!=end || delta.OldPosition<prefix.SegmentStart ||
                delta.OldLength+delta.NewLength!=1 ||
                !delta.NewText.All(Suggestion.Character)) return false;
            end=delta.NewEnd;
            version=version.Next;
        }
        return point.Position==end;
    }

    public Task<object> GetDescriptionAsync(IAsyncCompletionSession session,CompletionItem item,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult<object>(item.Properties.TryGetProperty(Key,out Item data)
            ? "API Emmet · "+data.Suggestion.Kind+"\n"+data.Suggestion.Description : "");
    }
}

[Export(typeof(IAsyncCompletionCommitManagerProvider))]
[Name("API Emmet segment guard")]
[ContentType("CSharp")]
[TextViewRole(PredefinedTextViewRoles.Editable)]
[Order(Before="default")]
internal sealed class SegmentGuard : IAsyncCompletionCommitManagerProvider,IAsyncCompletionCommitManager
{
    public IAsyncCompletionCommitManager GetOrCreate(ITextView view) => this;
    public System.Collections.Generic.IEnumerable<char> PotentialCommitCharacters => Array.Empty<char>();
    public bool ShouldCommitCompletion(IAsyncCompletionSession session,SnapshotPoint point,char typedChar,CancellationToken token)
        => false;

    public CommitResult TryCommit(IAsyncCompletionSession session,ITextBuffer buffer,CompletionItem item,char typedChar,CancellationToken token)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (item.Source is not CompletionSource source) return CommitResult.Unhandled;
        // Leave the native replacement and undo unit to the broker. No generation on Tab.
        if (!token.IsCancellationRequested && source.CanCommit(session,buffer,item)) return CommitResult.Unhandled;
        return new CommitResult(true,CommitBehavior.CancelCommit);
    }
}
