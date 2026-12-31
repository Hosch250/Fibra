using System.ComponentModel.Composition;
using Microsoft.VisualStudio.Commanding;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor.Commanding.Commands;
using Microsoft.VisualStudio.Utilities;
using StreamJsonRpc;
using Task = System.Threading.Tasks.Task;

namespace Fibra.VisualStudio;

/// <summary>
/// Renames a class or an animation in a .module.css file, together with its constant in C#. Visual Studio has no rename for
/// CSS, so this asks for the name in a dialog.
/// </summary>
[Export(typeof(ICommandHandler)), ContentType(StylesFiles.ContentType), Name("Fibra style renames")]
[method: ImportingConstructor]
internal sealed class StylesRenames(FibraLanguageClient client, StylesFiles files, UnsavedFiles unsaved) : ICommandHandler<RenameCommandArgs>
{
    private const string Title = "Rename";

    public string DisplayName => "Fibra style renames";

    public CommandState GetCommandState(RenameCommandArgs args) => files.PathOf(args.SubjectBuffer) is null ? CommandState.Unspecified : CommandState.Available;

    public bool ExecuteCommand(RenameCommandArgs args, CommandExecutionContext executionContext)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (files.PathOf(args.SubjectBuffer) is not { } path || !SolutionFiles.HasCsxm()) return false;
        if (args.TextView.Caret.Position.Point.GetPoint(args.SubjectBuffer, PositionAffinity.Successor) is not { } caret) return false;
        RenameAsync(path, caret).FileAndForget("fibra/renameStyle");
        return true;
    }

    private async Task RenameAsync(string path, SnapshotPoint caret)
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
        try
        {
            if (!client.IsReady) throw new InvalidOperationException("The Fibra language server is still starting. Try again in a moment.");
            if (await client.StyleNameAsync(path, caret, default) is not { Placeholder: var old }) throw new InvalidOperationException("There's no class or animation at the caret.");
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            var dialog = new NameDialog($"Rename '{old}' in CSS and C# to:", old) { Title = Title };
            // The file can't change while the dialog is open, but could have since the command.
            if (dialog.ShowModal() != true || dialog.NewName == old || caret.Snapshot != caret.Snapshot.TextBuffer.CurrentSnapshot) return;
            await client.RenameStyleAsync(path, caret, dialog.NewName, unsaved.CSharp(), default);
        }
        catch (Exception error) when (error is RemoteRpcException or InvalidOperationException)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            VsShellUtilities.ShowMessageBox(ServiceProvider.GlobalProvider, error.Message, Title, OLEMSGICON.OLEMSGICON_INFO, OLEMSGBUTTON.OLEMSGBUTTON_OK, OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);
        }
    }
}
