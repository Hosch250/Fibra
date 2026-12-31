using System.ComponentModel;
using System.Diagnostics;

namespace Fibra;

/// <summary>An immutable description of what to render. Creating one doesn't run any component.</summary>
public abstract class Element(object? key)
{
    /// <summary>Tells the elements of a list apart. Null when there is none.</summary>
    public object? Key { get; } = key;
}

/// <summary>An HTML element. <paramref name="props"/> is the catalog's props object, or null.</summary>
public sealed class IntrinsicElement(string tag, object? key, object? props, IReadOnlyList<Node?> children) : Element(key)
{
    /// <summary>The name, such as "div".</summary>
    public string Tag { get; } = tag;
    /// <summary>The attributes and event handlers, or null.</summary>
    public object? Props { get; } = props;
    /// <summary>What's inside the element.</summary>
    public IReadOnlyList<Node?> Children { get; } = children;
}

/// <summary>An element that stands for a component.</summary>
public abstract class ComponentElement(object? key) : Element(key)
{
    /// <summary>The class of the component.</summary>
    public abstract Type ComponentType { get; }
    /// <summary>Whether the component is marked [Memo].</summary>
    public abstract bool IsMemo { get; }
    /// <summary>By the props record's equality.</summary>
    public abstract bool HasSameProps(ComponentElement other);
    /// <inheritdoc cref="IComponent{TProps}.HookSignature"/>
    public abstract string HookSignature { get; }
    internal abstract object? Props { get; }
    /// <summary>The same element with other props, for DevTools.</summary>
    internal abstract ComponentElement With(object props);
    /// <summary>Runs the component's code. Only the renderer does that, because the hooks need it.</summary>
    public abstract Node? Render();
}

/// <summary>Renders through a static generic call, so there is no reflection and trimming works.</summary>
public sealed class ComponentElement<TComponent, TProps>(TProps props, object? key) : ComponentElement(key)
    where TComponent : IComponent<TProps>
{
    private static readonly bool HasMemoAttribute = typeof(TComponent).IsDefined(typeof(MemoAttribute), inherit: false);

    private readonly TProps _props = props;

    /// <inheritdoc/>
    public override Type ComponentType => typeof(TComponent);
    /// <inheritdoc/>
    public override bool IsMemo => HasMemoAttribute;
    /// <inheritdoc/>
    public override bool HasSameProps(ComponentElement other) =>
        other is ComponentElement<TComponent, TProps> same && EqualityComparer<TProps>.Default.Equals(_props, same._props);
    /// <inheritdoc/>
    public override string HookSignature => TComponent.HookSignature;
    internal override object? Props => _props;
    internal override ComponentElement With(object props) => new ComponentElement<TComponent, TProps>((TProps)props, Key);
    /// <inheritdoc/>
    public override Node? Render() => TComponent.Render(_props);
}

/// <summary>What the class of a component implements. The compiler writes it for .csxm files.</summary>
public interface IComponent<TProps>
{
    /// <summary>Returns what the component shows.</summary>
    static abstract Node? Render(TProps props);

    /// <summary>Describes the component's hooks. When hot reload changes it, the component starts over with new state (spec 6.5).</summary>
    static virtual string HookSignature => "";
}

/// <summary>The base of the props of all components.</summary>
public abstract record PropsBase;

/// <summary>Marks a class as a component, so that its tag works in markup. The compiler adds it for .csxm files.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ComponentAttribute : Attribute;

/// <summary>Generated on a class with the text of a CSS file, for hot reload (spec 6.5).</summary>
[AttributeUsage(AttributeTargets.Class), EditorBrowsable(EditorBrowsableState.Never)]
public sealed class StylesheetAttribute(string path) : Attribute
{
    /// <summary>In the project, with forward slashes.</summary>
    public string Path { get; } = path;
}

/// <summary>
/// Generated on the code of a component, with the components that it uses, for hot reload (spec 6.5). Nothing reads it: what counts
/// is that it changes when they do. Release builds leave it out.
/// </summary>
[AttributeUsage(AttributeTargets.Method), Conditional("DEBUG"), EditorBrowsable(EditorBrowsableState.Never)]
public sealed class UsesAttribute : Attribute
{
    /// <summary>Takes the names of the components.</summary>
    public UsesAttribute(string components) => _ = components;
}
