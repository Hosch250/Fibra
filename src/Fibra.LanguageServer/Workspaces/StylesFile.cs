using Fibra.Compiler.Css;
using Fibra.LanguageServer.Features;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Fibra.LanguageServer.Workspaces;

/// <summary>A .module.css file, whose names are constants in C# (spec 5.12).</summary>
/// <param name="project">The one whose code has the constants.</param>
internal sealed class StylesFile(string path, SourceText text, FibraProject project)
{
    public string Path => path;
    public SourceText Text => text;
    public FibraProject Project => project;

    public CssModule Css { get; } = new(text.ToString());

    /// <summary>The name that has a constant. Another name for the same constant is an error (CSX0401).</summary>
    public CssName? OwnerOf(CssNameKind kind, string constant) => Css.Names.FirstOrDefault(use => use.Kind == kind && StylesWriter.ConstantName(use.Name) == constant);

    public CssName? OwnerOf(ISymbol constant) => OwnerOf(KindOf(constant), constant.Name);

    private static CssNameKind KindOf(ISymbol constant) =>
        constant.ContainingType is { Name: StylesWriter.KeyframesClass, ContainingType: not null } ? CssNameKind.Keyframes : CssNameKind.Class;

    /// <summary>Everywhere that the file has the name.</summary>
    public IEnumerable<SourceSpan> UsesOf(CssName name) =>
        Css.Names.Where(use => use.Kind == name.Kind && use.Name == name.Name).Select(SpanOf);

    public SourceSpan SpanOf(CssName use) => new(path, text, new(use.Start, use.Length));

    /// <summary>A caret at either end of a name is on it.</summary>
    public CssName? NameAt(int position) => Css.Names.FirstOrDefault(use => use.Start <= position && position <= use.Start + use.Length);

    /// <summary>One in each project that has the file. Empty when the name has no constant, because of an error.</summary>
    public async Task<List<ISymbol>> ConstantsOfAsync(Snapshot snapshot, CssName owner, CancellationToken cancel)
    {
        var name = StylesWriter.ConstantName(owner.Name);
        var constants = new List<ISymbol>();
        if (OwnerOf(owner.Kind, name)?.Name != owner.Name) return constants;
        foreach (var user in ProjectsWith(snapshot, path))
        {
            var (space, type) = (user.Settings.DefaultNamespace(path), StylesWriter.ClassName(path));
            var compilation = await snapshot.Solution.GetProject(user.Id)!.GetCompilationAsync(cancel);
            if (owner.Kind == CssNameKind.Keyframes) type += "+" + StylesWriter.KeyframesClass;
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
