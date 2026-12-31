using System.ComponentModel.Composition;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Utilities;

namespace Fibra.VisualStudio;

/// <summary>
/// Tells the server about open .module.css files, as Visual Studio does for .csxm files. So errors show while typing, and a
/// rename finds the right place. Declaring the content type of CSS in <see cref="FibraLanguageClient"/> would give the server
/// all other CSS files too.
/// </summary>
[Export, Export(typeof(IWpfTextViewCreationListener)), ContentType(ContentType), TextViewRole(PredefinedTextViewRoles.Document)]
internal sealed class StylesFiles : IWpfTextViewCreationListener
{
    public const string ContentType = "css";

    private readonly FibraLanguageClient _client;
    private readonly ITextDocumentFactoryService _documents;
    private readonly Dictionary<ITextBuffer, OpenFile> _open = [];

    [ImportingConstructor]
    public StylesFiles(FibraLanguageClient client, ITextDocumentFactoryService documents)
    {
        (_client, _documents) = (client, documents);
        client.Started += () => TellAllAsync().FileAndForget("fibra/styles");
    }

    /// <summary>The path of a file that has constants in C#. Null for other CSS files.</summary>
    public string? PathOf(ITextBuffer buffer) =>
        _documents.TryGetTextDocument(buffer, out var document) && document.FilePath.EndsWith(".module.css", StringComparison.OrdinalIgnoreCase) ? document.FilePath : null;

    public void TextViewCreated(IWpfTextView textView)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        var buffer = textView.TextDataModel.DocumentBuffer;
        if (PathOf(buffer) is not { } path || !SolutionFiles.HasCsxm()) return;
        _client.LoadAsync().FileAndForget("fibra/load");
        if (!_open.TryGetValue(buffer, out var file))
        {
            _open[buffer] = file = new(FibraLanguageClient.UriOf(path));
            buffer.Changed += TellChange;
            TellOpen(buffer, file);
        }
        // A file can have several views, such as those of a split window.
        file.Views++;
        textView.Closed += (_, _) => { if (--file.Views == 0) Close(buffer, file); };
    }

    private async System.Threading.Tasks.Task TellAllAsync()
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
        foreach (var file in _open) TellOpen(file.Key, file.Value);
    }

    private void TellOpen(ITextBuffer buffer, OpenFile file) =>
        _client.Notify("textDocument/didOpen", new { textDocument = new { uri = file.Uri, languageId = "css", version = 0, text = buffer.CurrentSnapshot.GetText() } });

    /// <summary>These files are small, so all of the text can go along.</summary>
    private void TellChange(object sender, TextContentChangedEventArgs e) =>
        _client.Notify("textDocument/didChange", new { textDocument = new { uri = _open[(ITextBuffer)sender].Uri }, contentChanges = new[] { new { text = e.After.GetText() } } });

    private void Close(ITextBuffer buffer, OpenFile file)
    {
        buffer.Changed -= TellChange;
        _open.Remove(buffer);
        _client.Notify("textDocument/didClose", new { textDocument = new { uri = file.Uri } });
    }

    private sealed class OpenFile(string uri)
    {
        public string Uri => uri;
        public int Views { get; set; }
    }
}
