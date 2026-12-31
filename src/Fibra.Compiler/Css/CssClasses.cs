namespace Fibra.Compiler.Css;

/// <summary>
/// The classes of a .module.css file, and what each is composed of. That's all that other files need of it, so a change of
/// anything else leaves them alone.
/// </summary>
public sealed class CssClasses(string path, CssModule module) : IEquatable<CssClasses>
{
    /// <param name="File">A path as <see cref="PathOf"/> gives it. Null for a class of the whole page.</param>
    public sealed record Part(string Name, string? File);

    private readonly Dictionary<string, Part[]> _parts = module.Classes.Select(c => c.Name).Distinct()
        .ToDictionary(name => name, name => module.Compositions.TryGetValue(name, out var parts) ? parts.Select(part => new Part(part.Name.Name, FileOf(path, part.Source))).ToArray() : []);

    public string Path { get; } = PathOf(path);

    public bool Has(string name) => _parts.ContainsKey(name);
    public IReadOnlyList<Part> PartsOf(string name) => _parts.TryGetValue(name, out var parts) ? parts : [];

    /// <summary>The file that something after "from" stands for: the same one if there's nothing, and null for "global".</summary>
    /// <param name="path">The file that has it.</param>
    public static string? FileOf(string path, CssSource? source) =>
        source is null ? PathOf(path) : source.Path is null ? null : PathOf(path[..(path.LastIndexOfAny(['/', '\\']) + 1)] + source.Path);

    /// <summary>The same for each way to write a path, so that two can be compared.</summary>
    public static string PathOf(string path) => (path[0] is '/' or '\\' ? "/" : "") + string.Join("/", CssFiles.Parts(path));

    public bool Equals(CssClasses? other) => other is not null && Path == other.Path && _parts.Count == other._parts.Count
        && _parts.Zip(other._parts, (a, b) => a.Key == b.Key && a.Value.SequenceEqual(b.Value)).All(isSame => isSame);
    public override bool Equals(object? other) => Equals(other as CssClasses);
    public override int GetHashCode() => (Path, _parts.Count).GetHashCode();
}
