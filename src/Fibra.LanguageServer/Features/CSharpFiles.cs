using Fibra.LanguageServer.Protocol;
using Fibra.LanguageServer.Workspaces;
using Microsoft.CodeAnalysis;

namespace Fibra.LanguageServer.Features;

/// <summary>
/// Requests that start in a .cs file. The editor's own C# support answers them too, but it doesn't see the code in .csxm
/// files, only the signatures that the generator gives it (spec 9.3).
/// </summary>
internal static class CSharpFiles
{
    public static bool IsCSharp(string path) => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);

    /// <summary>Only those outside of .cs files. The editor adds them to what its C# support finds.</summary>
    public static async Task<List<SourceSpan>> ReferencesAsync(Snapshot snapshot, string path, Position position, bool withDeclaration, CancellationToken cancel)
    {
        return await FindAsync(snapshot, path, position, cancel) is var (symbol, _) ? await ElsewhereAsync(snapshot, symbol, withDeclaration, cancel) : [];
    }

    /// <summary>Where files other than .cs files have the symbol.</summary>
    public static async Task<List<SourceSpan>> ElsewhereAsync(Snapshot snapshot, ISymbol symbol, bool withDeclaration, CancellationToken cancel)
    {
        var found = await SymbolFinding.ReferencesAsync(snapshot, symbol, cancel);
        if (withDeclaration) found.InsertRange(0, await DeclarationsElsewhereAsync(snapshot, symbol, cancel));
        return [.. found.Where(span => !IsCSharp(span.Path)).Distinct()];
    }

    /// <summary>In .csxm files, and in the CSS file of a constant.</summary>
    public static async Task<List<SourceSpan>> DeclarationsElsewhereAsync(Snapshot snapshot, ISymbol symbol, CancellationToken cancel) =>
        [.. (await SymbolFinding.DeclarationsAsync(snapshot, symbol, cancel)).Where(span => !IsCSharp(span.Path)), .. await StylesFeatures.UsesInCssAsync(snapshot, symbol, cancel)];

    /// <summary>Null when no .csxm or CSS file has the name. The editor's C# support can then rename it, and knows more about C#.</summary>
    public static async Task<PrepareRename?> PrepareRenameAsync(Snapshot snapshot, string path, Position position, CancellationToken cancel)
    {
        if ((await ReferencesAsync(snapshot, path, position, withDeclaration: true, cancel)).Count == 0) return null;
        if (await FindAsync(snapshot, path, position, cancel) is not var (symbol, name)) return null;
        return Rename.Target(symbol, name.Name) is null ? null : new(name.Text.ToRange(name.Span), name.Name);
    }

    /// <summary>In all files, .cs files too. Null for what <see cref="PrepareRenameAsync"/> leaves to others.</summary>
    /// <exception cref="ArgumentException">The new name can't be used. The message is for the user.</exception>
    public static async Task<WorkspaceEdit?> RenameAsync(Snapshot snapshot, string path, Position position, string newName, CancellationToken cancel)
    {
        if (await PrepareRenameAsync(snapshot, path, position, cancel) is null) return null;
        return await FindAsync(snapshot, path, position, cancel) is var (symbol, name) ? await Rename.GetEditAsync(snapshot, symbol, name.Name, newName, cancel) : null;
    }

    /// <summary>What a rename at the position changes.</summary>
    public static async Task<ISymbol?> TargetAsync(Snapshot snapshot, string path, Position position, CancellationToken cancel) =>
        await FindAsync(snapshot, path, position, cancel) is var (symbol, name) ? Rename.Target(symbol, name.Name) : null;

    /// <summary>What has its name at the position. Roslyn also finds the same symbol in other projects that have the file.</summary>
    public static async Task<(ISymbol Symbol, SourceSpan Name)?> FindAsync(Snapshot snapshot, string path, Position position, CancellationToken cancel)
    {
        if (snapshot.DocumentAt(path) is not { } document) return null;
        var text = await document.GetTextAsync(cancel);
        var name = Rename.NameAt(text, text.ToOffset(position));
        if (name.IsEmpty || await SymbolFinding.FindAsync(document, name.Start, cancel) is not { } symbol) return null;
        return (symbol, new(path, text, name));
    }
}
