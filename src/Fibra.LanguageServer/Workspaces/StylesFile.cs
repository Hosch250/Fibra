using Fibra.Compiler.Css;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Fibra.LanguageServer.Workspaces;

/// <summary>A .module.css file, whose class names are constants in C# (spec 5.12).</summary>
/// <param name="project">The one whose code has the constants.</param>
internal sealed class StylesFile(string path, SourceText text, FibraProject project)
{
    public string Path => path;
    public SourceText Text => text;
    public FibraProject Project => project;

    /// <summary>Its class names, as often as they are used.</summary>
    public IReadOnlyList<CssClass> Classes { get; } = new CssModule(text.ToString()).Classes;

    /// <summary>The name that has a constant. Another name for the same constant is an error (CSX0401).</summary>
    public CssClass? OwnerOf(string constant) => Classes.FirstOrDefault(use => StylesWriter.ConstantName(use.Name) == constant);

    /// <summary>A caret at either end of a name is on it.</summary>
    public CssClass? ClassAt(int position) => Classes.FirstOrDefault(use => use.Start <= position && position <= use.Start + use.Length);

    /// <summary>One in each project that has the file. Empty when the name has no constant, because of an error.</summary>
    public async Task<List<ISymbol>> ConstantsOfAsync(Snapshot snapshot, string className, CancellationToken cancel)
    {
        var name = StylesWriter.ConstantName(className);
        var constants = new List<ISymbol>();
        if (OwnerOf(name)?.Name != className) return constants;
        foreach (var user in ProjectsWith(snapshot, path))
        {
            var (space, type) = (user.Settings.DefaultNamespace(path), StylesWriter.ClassName(path));
            var compilation = await snapshot.Solution.GetProject(user.Id)!.GetCompilationAsync(cancel);
            constants.AddRange(compilation?.Assembly.GetTypeByMetadataName(space == "" ? type : $"{space}.{type}")?.GetMembers(name) ?? []);
        }
        return constants;
    }

    /// <summary>Those of all projects with components. A file that several projects have is there once.</summary>
    public static async Task<List<StylesFile>> AllAsync(Snapshot snapshot, CancellationToken cancel)
    {
        var files = new List<StylesFile>();
        foreach (var (id, project) in snapshot.Projects)
            foreach (var document in snapshot.Solution.GetProject(id)!.AdditionalDocuments.Where(d => IsModule(d.FilePath)))
                files.Add(new(document.FilePath!, await document.GetTextAsync(cancel), project));
        return [.. files.DistinctBy(file => file.Path, Snapshot.PathComparer)];
    }

    public static async Task<StylesFile?> FindAsync(Snapshot snapshot, string path, CancellationToken cancel)
    {
        if (ProjectsWith(snapshot, path).FirstOrDefault() is not { } project) return null;
        var id = snapshot.Solution.GetDocumentIdsWithFilePath(path).First(id => id.ProjectId == project.Id);
        return snapshot.Solution.GetAdditionalDocument(id) is { } document ? new(document.FilePath!, await document.GetTextAsync(cancel), project) : null;
    }

    private static IEnumerable<FibraProject> ProjectsWith(Snapshot snapshot, string path) =>
        snapshot.Solution.GetDocumentIdsWithFilePath(path).Select(id => snapshot.Projects.GetValueOrDefault(id.ProjectId)).OfType<FibraProject>();

    /// <summary>The file that a constant, or the class with the constants, comes from. Null for other symbols.</summary>
    public static async Task<StylesFile?> OfAsync(Snapshot snapshot, ISymbol symbol, CancellationToken cancel)
    {
        if (symbol.Locations is not [{ SourceTree: { } tree }] || snapshot.Solution.GetDocument(tree) is not SourceGeneratedDocument generated) return null;
        if (!snapshot.Projects.TryGetValue(generated.Project.Id, out var project)) return null;
        var document = generated.Project.AdditionalDocuments.FirstOrDefault(d => IsModule(d.FilePath) && project.Settings.HintName(d.FilePath!) == generated.HintName);
        return document is null ? null : new(document.FilePath!, await document.GetTextAsync(cancel), project);
    }

    private static bool IsModule(string? path) => path is not null && CssFiles.IsModule(path);
}
