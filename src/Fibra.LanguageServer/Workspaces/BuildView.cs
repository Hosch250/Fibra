using Fibra.Compiler;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Fibra.LanguageServer.Workspaces;

/// <summary>
/// A file as a build lowers it. The documents in a <see cref="Snapshot"/> also have what is wrong, so that editor
/// features work in it. A build leaves that out, so that an error doesn't cause others.
/// </summary>
internal static class BuildView
{
    public static async Task<(CsxFile File, Document Document)> GetAsync(Snapshot snapshot, CsxFile file, CancellationToken cancel)
    {
        var project = snapshot.ProjectOf(file);
        var types = await FindTypesAsync(snapshot, project, cancel);
        var clashes = NameClashes.Find(types);
        var index = project.IndexWith(types);
        var hasOtherIndex = !index.Equals(project.Index);
        var hasErrors = file.Lowered.Diagnostics.Any(d => !d.IsWarning);

        var solution = snapshot.Solution;
        foreach (var other in snapshot.Files.Values.Where(f => f.Id.ProjectId == project.Id))
        {
            if (!clashes.Concern(other.Path) && !((hasErrors || hasOtherIndex) && other == file)) continue;
            var lowered = other.WithText(other.Text, project.OptionsFor(other.Path, Bodies.Valid) with { Clashes = clashes, Components = index });
            solution = solution.WithDocumentText(other.Id, SourceText.From(lowered.Code.Text));
            if (other == file) file = lowered;
        }
        return (file, solution.GetDocument(file.Id)!);
    }

    /// <summary>The project's types in .csxm files, and those in .cs files whose name matters for the lowering.</summary>
    private static async Task<List<DeclaredType>> FindTypesAsync(Snapshot snapshot, FibraProject project, CancellationToken cancel)
    {
        var types = project.Types.ToList();
        var names = project.OwnComponents.SelectMany(c => c.ChildrenType is var (children, _) ? [c.Name, children] : new[] { c.Name }).ToHashSet();
        if (await snapshot.Solution.GetProject(project.Id)!.GetCompilationAsync(cancel) is not { } compilation) return types;

        var inCSharp = compilation.GetSymbolsWithName(names.Contains, SymbolFilter.Type, cancel)
            .SelectMany(type => type.DeclaringSyntaxReferences)
            .Where(at => IsWritten(at.SyntaxTree))
            .Select(at => DeclaredType.From(at.GetSyntax(cancel), at.SyntaxTree.FilePath)).OfType<DeclaredType>();
        return [.. types, .. inCSharp];

        bool IsWritten(SyntaxTree tree) => snapshot.Solution.GetDocument(tree) is { } document and not SourceGeneratedDocument && snapshot.FileOf(document.Id) is null;
    }
}
