using Fibra.LanguageServer.Protocol;
using Fibra.LanguageServer.Workspaces;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Text;

namespace Fibra.LanguageServer.Features;

/// <summary>
/// A rename that Visual Studio's own C# support does, in the .cs files (spec 9.3). The server does the other files. It finds
/// out what there is to rename before that, while its files still have the old name.
/// </summary>
internal sealed class RenameElsewhere(Snapshot before, ISymbol symbol)
{
    private (string NewName, WorkspaceEdit Others, WorkspaceEdit Done)? _edits;

    public Snapshot Before => before;

    /// <summary>Null when no .csxm or CSS file has the name.</summary>
    /// <param name="rqName">See <see cref="RqName"/>.</param>
    /// <param name="project">The .csproj file of a project that uses or declares the symbol. Others can have a type with the same name.</param>
    public static async Task<RenameElsewhere?> FindAsync(Snapshot snapshot, string rqName, string project, CancellationToken cancel)
    {
        foreach (var id in ProjectsBelow(snapshot.Solution, project))
        {
            var named = await SymbolFinder.FindSourceDeclarationsAsync(snapshot.Solution.GetProject(id)!, name => rqName.Contains($"({name}"), cancel);
            if (named.FirstOrDefault(symbol => RqName.Of(symbol) == rqName) is { } found) return await ForAsync(snapshot, found, cancel);
        }
        return null;
    }

    /// <summary>For a symbol without such a name, for example a parameter of a record. Null for all others.</summary>
    public static async Task<RenameElsewhere?> FindAsync(Snapshot snapshot, string path, string text, Position position, CancellationToken cancel)
    {
        // The server only has what's on disk.
        snapshot = await snapshot.WithTextAsync(path, SourceText.From(text), cancel);
        return await CSharpFiles.TargetAsync(snapshot, path, position, cancel) is { } symbol && RqName.Of(symbol) is null ? await ForAsync(snapshot, symbol, cancel) : null;
    }

    private static async Task<RenameElsewhere?> ForAsync(Snapshot snapshot, ISymbol symbol, CancellationToken cancel) =>
        (await CSharpFiles.ElsewhereAsync(snapshot, symbol, withDeclaration: true, cancel)).Count > 0 ? new(snapshot, symbol) : null;

    /// <returns>The changes in the .csxm and CSS files, and those that Visual Studio makes in the .cs files.</returns>
    /// <exception cref="ArgumentException">The new name can't be used. The message is for the user.</exception>
    public async Task<(WorkspaceEdit Others, WorkspaceEdit Done)> GetEditsAsync(string newName, CancellationToken cancel)
    {
        // With a class, its file can have another name by now, and then the edits couldn't be found again.
        if (_edits is var (name, others, done) && name == newName) return (others, done);
        var files = (await Rename.GetEditAsync(before, symbol, symbol.Name, newName, cancel))!.Changes.ToLookup(file => CSharpFiles.IsCSharp(Conversions.ToPath(file.Key)));
        _edits = (newName, others = new(files[false].ToDictionary()), done = new(files[true].ToDictionary()));
        return (others, done);
    }

    /// <summary>The project itself, and those that it refers to.</summary>
    private static IEnumerable<ProjectId> ProjectsBelow(Solution solution, string path) =>
        solution.Projects.Where(project => Snapshot.PathComparer.Equals(project.FilePath, path)).Select(project => project.Id)
            .SelectMany(id => solution.GetProjectDependencyGraph().GetProjectsThatThisProjectTransitivelyDependsOn(id).Prepend(id));
}
