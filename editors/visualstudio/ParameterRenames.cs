using System.ComponentModel.Composition;
using Microsoft.VisualStudio.Commanding;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor.Commanding.Commands;
using Microsoft.VisualStudio.Utilities;
using Task = System.Threading.Tasks.Task;

namespace Fibra.VisualStudio;

/// <summary>
/// Renames that <see cref="CSharpRenames"/> isn't told about: of parameters, such as those of a record, and of the names in
/// a tuple. This asks the server when a rename starts, and sees by the text what the new name is when it ends.
/// </summary>
[Export(typeof(ICommandHandler)), ContentType("CSharp"), Name("Fibra renames"), Order(Before = "Rename Command Handler")]
[method: ImportingConstructor]
internal sealed class ParameterRenames(FibraLanguageClient client, ITextDocumentFactoryService documents) : ICommandHandler<RenameCommandArgs>
{
    private CancellationTokenSource _following = new();

    public string DisplayName => "Fibra renames";

    public CommandState GetCommandState(RenameCommandArgs args) => CommandState.Unspecified;

    /// <summary>Returns false, so that Visual Studio's rename starts.</summary>
    public bool ExecuteCommand(RenameCommandArgs args, CommandExecutionContext executionContext)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        var buffer = args.SubjectBuffer;
        // The command also works during a rename, for its options.
        if (IsRenaming(buffer) || !documents.TryGetTextDocument(buffer, out var document) || !SolutionFiles.HasCsxm()) return false;
        if (args.TextView.Caret.Position.Point.GetPoint(buffer, PositionAffinity.Successor) is not { } caret) return false;
        _following.Cancel();
        _following = new();
        FollowAsync(document.FilePath, caret, _following.Token).FileAndForget("fibra/rename");
        return false;
    }

    private async Task FollowAsync(string path, SnapshotPoint caret, CancellationToken cancel)
    {
        try
        {
            var renamed = NewNameAsync(caret, cancel);
            if (await client.RenamingAtAsync(path, caret, cancel) && await renamed is { } newName) await client.RenamedAsync(newName);
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>Waits until the rename ends. Null when nothing was renamed.</summary>
    private static async Task<string?> NewNameAsync(SnapshotPoint caret, CancellationToken cancel)
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancel);
        var buffer = caret.Snapshot.TextBuffer;
        var name = NameAt(caret);
        var tracked = caret.Snapshot.CreateTrackingSpan(name, SpanTrackingMode.EdgeInclusive);
        // It starts after this command, or not at all.
        for (var wait = 0; wait < 50 && !IsRenaming(buffer); wait++) await Task.Delay(100, cancel);
        while (IsRenaming(buffer)) await Task.Delay(100, cancel);
        var newName = NameAt(tracked.GetStartPoint(buffer.CurrentSnapshot)).GetText();
        return newName == name.GetText() ? null : newName;
    }

    /// <summary>
    /// During a rename, Visual Studio only lets the user type in the name. Not while it changes the text itself, but then
    /// this thread is busy with that.
    /// </summary>
    private static bool IsRenaming(ITextBuffer buffer) => buffer.GetReadOnlyExtents(new Span(0, buffer.CurrentSnapshot.Length)).Count > 0;

    private static SnapshotSpan NameAt(SnapshotPoint point)
    {
        var (text, start, end) = (point.Snapshot, point.Position, point.Position);
        while (start > 0 && IsInName(text[start - 1])) start--;
        while (end < text.Length && IsInName(text[end])) end++;
        return new(text, Span.FromBounds(start, end));
    }

    private static bool IsInName(char character) => char.IsLetterOrDigit(character) || character == '_';
}
