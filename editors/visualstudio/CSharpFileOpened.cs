using System.ComponentModel.Composition;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Utilities;

namespace Fibra.VisualStudio;

/// <summary>
/// Starts the server for .cs files too, because a rename there needs it. Loading the projects takes a while, which would be
/// noticed if it only began with the rename.
/// </summary>
[Export(typeof(IWpfTextViewCreationListener)), ContentType("CSharp"), TextViewRole(PredefinedTextViewRoles.PrimaryDocument)]
[method: ImportingConstructor]
internal sealed class CSharpFileOpened(FibraLanguageClient client) : IWpfTextViewCreationListener
{
    public void TextViewCreated(IWpfTextView textView)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (SolutionFiles.HasCsxm()) client.LoadAsync().FileAndForget("fibra/load");
    }
}
