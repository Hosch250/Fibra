namespace Fibra.Compiler.Css;

/// <summary>Finds the classes that a class is composed of, in all .module.css files of a project (spec 5.12).</summary>
public sealed class CssComposer(IEnumerable<CssClasses> files, ProjectSettings project)
{
    private readonly Dictionary<string, CssClasses> _files = files.GroupBy(file => file.Path, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

    /// <summary>What a constant has: the names in the bundle of the class and all that it's composed of, with spaces between them.</summary>
    public string NamesOf(string path, string name)
    {
        var found = new List<CssClasses.Part>();
        Add(PartFor(name, CssClasses.PathOf(path)));
        return string.Join(" ", found.Select(part => part.File is { } file ? part.Name + CssFiles.Suffix(project.AssemblyName, project.RelativePath(file)) : part.Name));

        void Add(CssClasses.Part part)
        {
            if (found.Contains(part)) return;
            found.Add(part);
            foreach (var other in PartsOf(part)) Add(other);
        }
    }

    public IEnumerable<CsxDiagnostic> Diagnose(string path, CssModule module)
    {
        foreach (var (start, length, message) in module.WrongCompositions) yield return new(DiagnosticIds.WrongComposes, message, new(start, length));
        if (!_files.TryGetValue(CssClasses.PathOf(path), out var file)) yield break;

        foreach (var (name, source) in module.AllCompositions)
            if (FindMissing(file, name, source) is { } missing) yield return missing;
        foreach (var composition in module.Compositions)
            if (FindCircle(file, composition.Key, composition.Value) is { } circle) yield return circle;
    }

    private CsxDiagnostic? FindMissing(CssClasses file, CssName name, CssSource? source)
    {
        if (CssClasses.FileOf(file.Path, source) is not { } path) return null;
        if (_files.TryGetValue(path, out var other))
            return other.Has(name.Name) ? null : Missing($"There's no class '.{name.Name}' in {(source is null ? "this file" : $"'{source.Path}'")}.", name.Start, name.Length);
        return Missing(CssFiles.IsModule(path) ? $"There's no '{source!.Path}' in this project. The path counts from the folder of this file."
            : $"'{source!.Path}' isn't a .module.css file. For classes of other files, write 'from global'.", source.Start, source.Length);
    }

    private static CsxDiagnostic Missing(string message, int start, int length) => new(DiagnosticIds.MissingComposed, message, new(start, length));

    /// <summary>The first part that leads back to the class.</summary>
    private CsxDiagnostic? FindCircle(CssClasses file, string name, List<CssComposition> compositions)
    {
        var self = new CssClasses.Part(name, file.Path);
        var part = compositions.FirstOrDefault(part => LeadsTo(PartFor(part.Name.Name, CssClasses.FileOf(file.Path, part.Source)), self, []));
        return part is null ? null : new(DiagnosticIds.CircleOfComposes, $"'.{name}' is composed of itself.", new(part.Name.Start, part.Name.Length));
    }

    private bool LeadsTo(CssClasses.Part part, CssClasses.Part goal, HashSet<CssClasses.Part> visited) =>
        part == goal || visited.Add(part) && PartsOf(part).Any(other => LeadsTo(other, goal, visited));

    private IEnumerable<CssClasses.Part> PartsOf(CssClasses.Part part) =>
        part.File is { } path && _files.TryGetValue(path, out var file) ? file.PartsOf(part.Name).Select(other => PartFor(other.Name, other.File)) : [];

    /// <summary>With the path that the file really has, because the suffix depends on it. "composes" can have it in another case.</summary>
    private CssClasses.Part PartFor(string name, string? path) => new(name, path is not null && _files.TryGetValue(path, out var file) ? file.Path : path);
}
