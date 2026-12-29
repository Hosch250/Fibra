using Fibra.LanguageServer.Protocol;
using Fibra.LanguageServer.Workspaces;

namespace Fibra.LanguageServer;

/// <summary>
/// What the server does in files of other languages. Editors only ask about .csxm files by themselves, and each other file
/// has features from its own language server, which must stay as they are.
/// </summary>
internal static class OtherFiles
{
    private static readonly object[] Files = [new { scheme = "file", pattern = "**/*.module.css" }];

    /// <summary>For client/registerCapability.</summary>
    public static List<object> Registrations(ClientCapabilities? editor)
    {
        var registrations = new List<object>();
        if (editor?.Workspace?.DidChangeWatchedFiles is { DynamicRegistration: true }) registrations.Add(FileChanges.Registration);
        // Without the text of the file, positions would be wrong while it has changes that aren't saved.
        if (editor?.TextDocument is { Synchronization.DynamicRegistration: true } document)
        {
            Add("didOpen", new { documentSelector = Files });
            Add("didChange", new { documentSelector = Files, syncKind = 2 });
            Add("didClose", new { documentSelector = Files });
            // Without prepareProvider: VS Code would take its "no" for an answer, and not ask its own CSS support anymore.
            if (document.Rename is { DynamicRegistration: true }) Add("rename", new { documentSelector = Files });
            if (document.References is { DynamicRegistration: true }) Add("references", new { documentSelector = Files });
        }
        return registrations;

        void Add(string name, object options) => registrations.Add(new { id = "other-files-" + name, method = "textDocument/" + name, registerOptions = options });
    }
}
