using System.ComponentModel.Composition;
using Microsoft.VisualStudio.Commanding;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.FindAllReferences;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Editor.Commanding;
using Microsoft.VisualStudio.Text.Editor.Commanding.Commands;
using Microsoft.VisualStudio.Utilities;
using StreamJsonRpc;
using Task = System.Threading.Tasks.Task;

namespace Fibra.VisualStudio;

/// <summary>
/// Find All References in a .cs file. Visual Studio's C# support only knows the generated code of .csxm files. When one has
/// a use, the list comes from the server. Otherwise, Visual Studio searches as always, after the server's answer.
/// </summary>
[Export(typeof(ICommandHandler)), ContentType("CSharp"), Name("Fibra references"), Order(Before = "Find References Command Handler")]
[method: ImportingConstructor]
internal sealed class CSharpReferences(
    FibraLanguageClient client, UnsavedFiles unsaved, ITextDocumentFactoryService documents, IEditorCommandHandlerServiceFactory commands, CodeColors colors) : ICommandHandler<FindReferencesCommandArgs>
{
    private CancellationTokenSource _searching = new();
    private bool _isForVisualStudio;

    public string DisplayName => "Fibra references";

    public CommandState GetCommandState(FindReferencesCommandArgs args) => CommandState.Unspecified;

    public bool ExecuteCommand(FindReferencesCommandArgs args, CommandExecutionContext executionContext)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (_isForVisualStudio || !documents.TryGetTextDocument(args.SubjectBuffer, out var document) || !SolutionFiles.HasCsxm()) return false;
        if (args.TextView.Caret.Position.Point.GetPoint(args.SubjectBuffer, PositionAffinity.Successor) is not { } caret) return false;
        _searching.Cancel();
        _searching = new();
        SearchAsync(args.TextView, document.FilePath, caret, _searching.Token).FileAndForget("fibra/references");
        return true;
    }

    private async Task SearchAsync(ITextView view, string path, SnapshotPoint caret, CancellationToken cancel)
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancel);
        AllReferences? found = null;
        try { found = await client.ReferencesAsync(path, caret, unsaved.CSharp(), cancel); }
        catch (OperationCanceledException) { return; }
        // A problem in the server shouldn't keep the user from searching.
        catch (Exception error) when (error is RemoteRpcException or InvalidOperationException) { }
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancel);
        if (found is not null) Show(found);
        else if (!view.IsClosed) SearchAsAlways(view, caret);
    }

    /// <summary>Visual Studio searches for what's at the caret, which can be somewhere else by now.</summary>
    private void SearchAsAlways(ITextView view, SnapshotPoint searched)
    {
        var caret = view.Caret.Position.BufferPosition;
        var start = view.BufferGraph.MapUpToBuffer(searched.TranslateTo(searched.Snapshot.TextBuffer.CurrentSnapshot, PointTrackingMode.Positive), PointTrackingMode.Positive, PositionAffinity.Successor, view.TextBuffer);
        var hasMoved = start is not null && start != caret;
        _isForVisualStudio = true;
        try
        {
            if (hasMoved) view.Caret.MoveTo(start!.Value);
            commands.GetService(view).Execute((_, buffer) => new FindReferencesCommandArgs(view, buffer), null);
            if (hasMoved) view.Caret.MoveTo(caret);
        }
        finally { _isForVisualStudio = false; }
    }

    private void Show(AllReferences found)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        var name = found.Symbol.Substring(found.Symbol.LastIndexOf('.') + 1);
        var window = ((IFindAllReferencesService)Package.GetGlobalService(typeof(SVsFindAllReferences))).StartSearch($"'{name}' references");
        window.Manager.AddSource(new ReferencesSource(new(found, colors)), ReferencesTable.Columns);
        window.SetProgress(1);
    }
}
