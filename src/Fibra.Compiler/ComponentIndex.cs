namespace Fibra.Compiler;

public enum RestKind { None, Intrinsic, Component }

/// <summary>What the lowering needs to know about a component to lower its attributes, and to check its content.</summary>
/// <param name="Props">The declared props, without the [Rest] parameter.</param>
/// <param name="RestType">The rest type's last name, such as "ButtonProps".</param>
/// <param name="ChildrenFunction">The type of its "children" prop if that's a function (spec 2.3), or null.</param>
/// <param name="Callbacks">The props of type Action&lt;T&gt;, which a state setter can go to (spec 4.1).</param>
public sealed record ComponentSignature(
    string Name, IReadOnlyList<string> Props, string RestName, RestKind Rest, string RestType, bool IsLazy = false, string? ChildrenFunction = null,
    IReadOnlyList<string>? Callbacks = null)
{
    public IReadOnlyList<string> Callbacks { get; } = Callbacks ?? [];

    /// <summary>All parameters as text, for <see cref="ComponentIndex.DescribeAll"/>. Only for those of the same project, and empty in editors.</summary>
    public string Parameters { get; init; } = "";

    /// <summary>The type of its "children" prop as written, and that type's last name, if it isn't known to be a function.</summary>
    public (string Name, string Text)? ChildrenType { get; init; }

    public bool Equals(ComponentSignature? other) =>
        other is not null && (Name, RestName, Rest, RestType, IsLazy, ChildrenFunction, Parameters) == (other.Name, other.RestName, other.Rest, other.RestType, other.IsLazy, other.ChildrenFunction, other.Parameters)
        && ChildrenType == other.ChildrenType
        && Props.SequenceEqual(other.Props) && Callbacks.SequenceEqual(other.Callbacks);

    public override int GetHashCode() => Name.GetHashCode();
}

/// <summary>
/// What a file can use, by simple name: the lowering runs before C# binds names. Only the components that the lowering
/// treats differently from others make two indexes unequal, so that files aren't lowered again for the rest.
/// </summary>
public sealed class ComponentIndex : IEquatable<ComponentIndex>
{
    public static readonly ComponentIndex Empty = new([]);

    private readonly ComponentSignature[] _all;
    private readonly ComponentSignature[] _special;

    /// <param name="html">Null when the elements aren't known, and then their attributes aren't checked.</param>
    public ComponentIndex(IEnumerable<ComponentSignature> signatures, HtmlCatalog? html = null)
    {
        _all = [.. signatures];
        Html = html;
        var names = new HashSet<string>(_all.Where(s => s.Rest != RestKind.None || s.ChildrenFunction is not null || s.Callbacks.Count > 0 || s.Parameters != "").Select(s => s.Name));
        _special = [.. _all.Where(s => names.Contains(s.Name))];
    }

    public HtmlCatalog? Html { get; }

    /// <summary>With the content checked of the components whose "children" is a delegate of the project itself.</summary>
    /// <param name="types">Those of the project. Without some of them, C# reports wrong content.</param>
    public ComponentIndex WithDelegates(IEnumerable<DeclaredType> types)
    {
        // By name, as for components. A name that something else has too could be that.
        var delegates = new HashSet<string>(types.GroupBy(type => type.Name).Where(named => named.All(type => type.Kind == DeclaredType.Delegate)).Select(named => named.Key));
        return new(_all.Select(s => s.ChildrenType is var (name, text) && delegates.Contains(name) ? s with { ChildrenFunction = text } : s), Html);
    }

    public ComponentIndex Concat(ComponentIndex other) => new(_all.Concat(other._all), Html ?? other.Html);

    /// <summary>One with a [Rest] parameter. When two share a name, the first one counts: list the project's own first.</summary>
    /// <param name="tagName">May be qualified, as in "Ui.Button".</param>
    public ComponentSignature? FindRest(string tagName) => Named(tagName).FirstOrDefault(s => s.Rest != RestKind.None);

    /// <summary>The function type that the content must have. Null when any component with the name takes ordinary content.</summary>
    public string? ChildrenFunctionOf(string tagName)
    {
        var types = Named(tagName).Select(s => s.ChildrenFunction).ToList();
        return types.Contains(null) ? null : types.FirstOrDefault();
    }

    /// <summary>Whether the prop is an Action&lt;T&gt;, in every component with the name.</summary>
    public bool IsCallback(string tagName, string prop) => Named(tagName).ToList() is { Count: > 0 } named && named.All(s => s.Callbacks.Contains(prop));

    /// <summary>The components with one of the names, with their parameters. Without those whose parameters aren't known.</summary>
    public string DescribeAll(IEnumerable<string> names) => string.Join("; ", names.Distinct().SelectMany(Named).Where(s => s.Parameters != "").Select(s => s.Name + s.Parameters));

    private IEnumerable<ComponentSignature> Named(string tagName)
    {
        var name = tagName[(tagName.LastIndexOf('.') + 1)..];
        return _special.Where(s => s.Name == name);
    }

    public bool Equals(ComponentIndex? other) => other is not null && _special.SequenceEqual(other._special) && Equals(Html, other.Html);
    public override bool Equals(object? obj) => Equals(obj as ComponentIndex);
    public override int GetHashCode() => _special.Length;
}
