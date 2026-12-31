using System.Runtime.CompilerServices;
using Fibra.Compiler.Css;
using Fibra.LanguageServer.Features;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Fibra.LanguageServer.Workspaces;

/// <summary>A name in a .module.css file, at one of its places.</summary>
/// <param name="File">The one that the name belongs to. After "composes … from", that's another one.</param>
/// <param name="Name">The first place in that file.</param>
/// <param name="At">The place that was asked for.</param>
/// <param name="IsComposition">Whether that's after "composes".</param>
internal sealed record StylesName(StylesFile File, CssName Name, CssName At, bool IsComposition);

/// <summary>A .module.css file, whose names are constants in C# (spec 5.12).</summary>
/// <param name="project">The one whose code has the constants.</param>
internal sealed class StylesFile(string path, SourceText text, FibraProject project)
{
    public string Path => path;
    public SourceText Text => text;
    public FibraProject Project => project;

    /// <summary>Each text is only read once, because every change asks for all files.</summary>
    private static readonly ConditionalWeakTable<SourceText, CssModule> Read = [];
    public CssModule Css => Read.GetValue(text, text => new(text.ToString()));

    /// <summary>The name that has a constant. Another name for the same constant is an error (CSX0401).</summary>
    public CssName? OwnerOf(CssNameKind kind, string constant) => Css.Names.FirstOrDefault(use => use.Kind == kind && StylesWriter.ConstantName(use.Name) == constant);

    public CssName? OwnerOf(ISymbol constant) => OwnerOf(KindOf(constant), constant.Name);

    private static CssNameKind KindOf(ISymbol constant) =>
        constant.ContainingType is { Name: StylesWriter.KeyframesClass, ContainingType: not null } ? CssNameKind.Keyframes : CssNameKind.Class;

    /// <summary>Everywhere that the file has the name, without "composes".</summary>
    public IEnumerable<SourceSpan> UsesOf(CssName name) =>
        Css.Names.Where(use => use.Kind == name.Kind && use.Name == name.Name).Select(SpanOf);

    /// <summary>Where classes of any file are composed of this one.</summary>
    public async Task<List<SourceSpan>> CompositionsOfAsync(Snapshot snapshot, CssName name, CancellationToken cancel) => name.Kind != CssNameKind.Class ? []
        : [.. from file in await AllAsync(snapshot, cancel)
              from part in file.Css.AllCompositions
              where part.Name.Name == name.Name && IsSamePath(CssClasses.FileOf(file.Path, part.Source), path)
              select file.SpanOf(part.Name)];

    public SourceSpan SpanOf(CssName use) => new(path, text, new(use.Start, use.Length));

    /// <summary>A caret at either end of a name is on it.</summary>
    public async Task<StylesName?> NameAtAsync(Snapshot snapshot, int position, CancellationToken cancel)
    {
        if (Css.Names.FirstOrDefault(IsAt) is { } use) return new(this, use, use, IsComposition: false);
        if (Css.AllCompositions.FirstOrDefault(part => IsAt(part.Name)) is not { } part || await FileOfAsync(snapshot, part.Source, cancel) is not { } file) return null;
        return file.Css.Classes.FirstOrDefault(c => c.Name == part.Name.Name) is { } name ? new(file, name, part.Name, IsComposition: true) : null;

        bool IsAt(CssName name) => name.Start <= position && position <= name.Start + name.Length;
    }

    /// <summary>The file after "from", if the caret is on it.</summary>
    public async Task<StylesFile?> SourceAtAsync(Snapshot snapshot, int position, CancellationToken cancel) =>
        Css.AllCompositions.Select(part => part.Source).FirstOrDefault(source => source is not null && source.Start <= position && position <= source.Start + source.Length) is { } source
            ? await FileOfAsync(snapshot, source, cancel) : null;

    private async Task<StylesFile?> FileOfAsync(Snapshot snapshot, CssSource? source, CancellationToken cancel) =>
        source is null ? this : (await AllAsync(snapshot, cancel)).Find(file => IsSamePath(CssClasses.FileOf(path, source), file.Path));

    private static bool IsSamePath(string? path, string file) => Snapshot.PathComparer.Equals(path, CssClasses.PathOf(file));

    /// <summary>What "composes" can use in the project.</summary>
    public async Task<List<CssClasses>> ClassesOfProjectAsync(Snapshot snapshot, CancellationToken cancel) =>
        (await InProjectAsync(snapshot, project, cancel)).ConvertAll(file => new CssClasses(file.Path, file.Css));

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
        foreach (var project in snapshot.Projects.Values) files.AddRange(await InProjectAsync(snapshot, project, cancel));
        return [.. files.DistinctBy(file => file.Path, Snapshot.PathComparer)];
    }

    private static async Task<List<StylesFile>> InProjectAsync(Snapshot snapshot, FibraProject project, CancellationToken cancel)
    {
        var files = new List<StylesFile>();
        foreach (var document in snapshot.Solution.GetProject(project.Id)!.AdditionalDocuments.Where(d => IsModule(d.FilePath)))
            files.Add(new(document.FilePath!, await document.GetTextAsync(cancel), project));
        return files;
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
