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
        if (!_documents.TryGetTextDocument(buffer, out var document) || !SolutionFiles.HasCsxm()) return;
        if (!_open.TryGetValue(buffer, out var file))
        {
            _open[buffer] = file = new();
            buffer.Changed += TellChange;
            document.FileActionOccurred += TellRename;
            Open(buffer, file);
        }
        // A file can have several views, such as those of a split window.
        file.Views++;
        textView.Closed += (_, _) => { if (--file.Views == 0) Forget(buffer, document, file); };
    }

    /// <summary>Also for other CSS files, because a new name can make one of them a .module.css file.</summary>
    private void Open(ITextBuffer buffer, OpenFile file)
    {
        file.Uri = PathOf(buffer) is { } path ? FibraLanguageClient.UriOf(path) : null;
        if (file.Uri is null) return;
        _client.LoadAsync().FileAndForget("fibra/load");
        TellOpen(buffer, file);
    }

    private async System.Threading.Tasks.Task TellAllAsync()
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
        foreach (var file in _open) TellOpen(file.Key, file.Value);
    }

    private void TellOpen(ITextBuffer buffer, OpenFile file)
    {
        if (file.Uri is not null) _client.Notify("textDocument/didOpen", new { textDocument = new { uri = file.Uri, languageId = "css", version = 0, text = buffer.CurrentSnapshot.GetText() } });
    }

    /// <summary>These files are small, so all of the text can go along.</summary>
    private void TellChange(object sender, TextContentChangedEventArgs e)
    {
        if (_open[(ITextBuffer)sender].Uri is { } uri)
            _client.Notify("textDocument/didChange", new { textDocument = new { uri }, contentChanges = new[] { new { text = e.After.GetText() } } });
    }

    /// <summary>To the server, a file with a new name is another file.</summary>
    private void TellRename(object sender, TextDocumentFileActionEventArgs e)
    {
        if (!e.FileActionType.HasFlag(FileActionTypes.DocumentRenamed)) return;
        var buffer = ((ITextDocument)sender).TextBuffer;
        TellClose(_open[buffer]);
        Open(buffer, _open[buffer]);
    }

    private void TellClose(OpenFile file)
    {
        if (file.Uri is { } uri) _client.Notify("textDocument/didClose", new { textDocument = new { uri } });
    }

    private void Forget(ITextBuffer buffer, ITextDocument document, OpenFile file)
    {
        buffer.Changed -= TellChange;
        document.FileActionOccurred -= TellRename;
        _open.Remove(buffer);
        TellClose(file);
    }

    private sealed class OpenFile
    {
        /// <summary>Null for a file that isn't a .module.css file.</summary>
        public string? Uri { get; set; }
        public int Views { get; set; }
    }
}
