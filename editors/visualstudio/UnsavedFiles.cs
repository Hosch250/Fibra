using System.ComponentModel.Composition;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.TextManager.Interop;

namespace Fibra.VisualStudio;

/// <summary>Open .cs files with changes. Visual Studio doesn't tell the server about those, which reads them from the disk.</summary>
[Export]
[method: ImportingConstructor]
internal sealed class UnsavedFiles(IVsEditorAdaptersFactoryService editors, ITextDocumentFactoryService documents)
{
    public List<(string Path, string Text)> CSharp()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        var found = new List<(string, string)>();
        foreach (var file in new RunningDocumentTable(ServiceProvider.GlobalProvider))
        {
            if (!file.IsDocumentInitialized || !file.Moniker.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) continue;
            if (file.DocData is IVsTextBuffer text && editors.GetDocumentBuffer(text) is { } buffer && documents.TryGetTextDocument(buffer, out var document) && document.IsDirty)
                found.Add((file.Moniker, buffer.CurrentSnapshot.GetText()));
        }
        return found;
    }
}
