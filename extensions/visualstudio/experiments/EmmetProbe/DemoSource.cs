using System;
using System.Collections.Immutable;
using System.ComponentModel.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion.Data;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Utilities;

namespace EmmetProbe;

[Export(typeof(IAsyncCompletionSourceProvider))]
[Name("EmmetProbe")]
[ContentType("CSharp")]
[TextViewRole(PredefinedTextViewRoles.Editable)]
internal sealed class DemoProvider : IAsyncCompletionSourceProvider
{
    public IAsyncCompletionSource GetOrCreate(ITextView view) => new DemoSource();
}

internal sealed class DemoSource : IAsyncCompletionSource
{
    internal static bool Boundary(ITextSnapshot s, int start, int end)
    {
        bool Word(char c) => char.IsLetterOrDigit(c) || c == '_' || c == ':';
        return (start == 0 || !Word(s[start - 1])) && (end == s.Length || !Word(s[end]));
    }

    public CompletionStartData InitializeCompletion(CompletionTrigger trigger, SnapshotPoint point, CancellationToken token)
    {
        for (int n = Math.Min(point.Position, 8); n >= 4 && !token.IsCancellationRequested; n--)
        {
            var span = new SnapshotSpan(point - n, n);
            if ("api:demo".StartsWith(span.GetText(), StringComparison.Ordinal) &&
                Boundary(point.Snapshot, point.Position - n, point.Position))
                return new CompletionStartData(CompletionParticipation.ProvidesItems, span);
        }
        return CompletionStartData.DoesNotParticipateInCompletion;
    }

    public Task<CompletionContext> GetCompletionContextAsync(IAsyncCompletionSession session, CompletionTrigger trigger,
        SnapshotPoint point, SnapshotSpan span, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var text = span.GetText();
        return Task.FromResult(text.Length >= 4 && "api:demo".StartsWith(text, StringComparison.Ordinal)
            ? new CompletionContext(ImmutableArray.Create(new CompletionItem("api:demo", this)))
            : CompletionContext.Empty);
    }

    public Task<object> GetDescriptionAsync(IAsyncCompletionSession session, CompletionItem item, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult<object>("Synthetic EmmetProbe completion");
    }
}
