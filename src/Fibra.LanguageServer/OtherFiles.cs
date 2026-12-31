using Fibra.Compiler.Css;
using Fibra.LanguageServer.Features;
using Fibra.LanguageServer.Protocol;
using Fibra.LanguageServer.Workspaces;

namespace Fibra.LanguageServer;

/// <summary>
/// What the server does in files of other languages. Editors only ask about .csxm files by themselves, and each other file
/// has features from its own language server, which must stay as they are. So these answers only add what that one can't know.
/// </summary>
internal static class OtherFiles
{
    private const string Styles = "**/*.module.css";
    private const string CSharp = "**/*.cs";

    /// <summary>For client/registerCapability.</summary>
    public static List<object> Registrations(ClientCapabilities? editor)
    {
        var registrations = new List<object>();
        if (editor?.Workspace?.DidChangeWatchedFiles is { DynamicRegistration: true }) registrations.Add(FileChanges.Registration);
        // Without the text of the file, positions would be wrong while it has changes that aren't saved.
        if (editor?.TextDocument is { Synchronization.DynamicRegistration: true } document)
        {
            Add("didOpen", new { documentSelector = Files(Styles, CSharp) });
            Add("didChange", new { documentSelector = Files(Styles, CSharp), syncKind = 2 });
            Add("didClose", new { documentSelector = Files(Styles, CSharp) });
            // Without prepareProvider: VS Code would take its "no" for an answer, and not ask its own CSS support anymore.
            // Not for C#: that only works before the editor's C# support is asked, which the VS Code extension takes care of.
            if (document.Rename is { DynamicRegistration: true }) Add("rename", new { documentSelector = Files(Styles) });
            if (document.Definition is { DynamicRegistration: true }) Add("definition", new { documentSelector = Files(Styles) });
            if (document.References is { DynamicRegistration: true }) Add("references", new { documentSelector = Files(Styles, CSharp) });
        }
        return registrations;

        void Add(string name, object options) => registrations.Add(new { id = "other-files-" + name, method = "textDocument/" + name, registerOptions = options });
    }

    private static object[] Files(params string[] patterns) => [.. patterns.Select(pattern => new { scheme = "file", pattern })];

    public static bool Has(string path) => CssFiles.IsModule(path) || CSharpFiles.IsCSharp(path);

    public static async Task<List<SourceSpan>> ReferencesAsync(Snapshot snapshot, string path, Position position, bool withDeclaration, CancellationToken cancel)
    {
        if (CSharpFiles.IsCSharp(path)) return await CSharpFiles.ReferencesAsync(snapshot, path, position, withDeclaration, cancel);
        return await StylesFile.FindAsync(snapshot, path, cancel) is { } file ? await StylesFeatures.UsesElsewhereAsync(snapshot, file, file.Text.ToOffset(position), cancel) : [];
    }

    /// <summary>Only in CSS, for "composes".</summary>
    public static async Task<SourceSpan?> DefinitionAsync(Snapshot snapshot, string path, Position position, CancellationToken cancel) =>
        CssFiles.IsModule(path) && await StylesFile.FindAsync(snapshot, path, cancel) is { } file ? await StylesFeatures.ComposedAsync(snapshot, file, file.Text.ToOffset(position), cancel) : null;

    /// <summary>Null when there's nothing to rename, or the editor's own support for the language can do it.</summary>
    public static async Task<PrepareRename?> PrepareRenameAsync(Snapshot snapshot, string path, Position position, CancellationToken cancel)
    {
        if (CSharpFiles.IsCSharp(path)) return await CSharpFiles.PrepareRenameAsync(snapshot, path, position, cancel);
        return await StylesFile.FindAsync(snapshot, path, cancel) is { } file ? await StylesRename.PrepareAsync(snapshot, file, file.Text.ToOffset(position), cancel) : null;
    }

    /// <exception cref="ArgumentException">The new name can't be used. The message is for the user.</exception>
    public static async Task<WorkspaceEdit?> RenameAsync(Snapshot snapshot, string path, Position position, string newName, CancellationToken cancel)
    {
        if (CSharpFiles.IsCSharp(path)) return await CSharpFiles.RenameAsync(snapshot, path, position, newName, cancel);
        return await StylesFile.FindAsync(snapshot, path, cancel) is { } file ? await StylesRename.FromCssAsync(snapshot, file, file.Text.ToOffset(position), newName, cancel) : null;
    }
}
