namespace Fibra;

/// <summary>
/// The base of a context (spec 4.5): a partial class with a static "Default". The generator adds "Create", which
/// &lt;ThemeContext value={…}&gt; lowers to, and the hook "Use".
/// </summary>
public abstract class Context<T>;

/// <summary>Reads contexts.</summary>
public static class Context
{
    /// <summary>For generated code. Components call "Use" on the context instead.</summary>
    public static T Read<T>(Type context, Func<T> defaultValue) => Dispatcher.Required.ReadContext(context, defaultValue);
}

/// <summary>Provides a context's value to everything below it.</summary>
public abstract class ContextElement(Type context, Children children, object? key) : Element(key)
{
    /// <summary>The class of the context.</summary>
    public Type Context { get; } = context;
    /// <summary>What gets the value.</summary>
    public Children Children { get; } = children;
    /// <summary>Whether what's below needs no render because of this value.</summary>
    public abstract bool HasSameValue(ContextElement other);
    internal abstract object? Shown { get; }
}

/// <summary>Provides a context's value of type T. "Create" of the context makes one.</summary>
public sealed class ContextElement<T>(Type context, T value, Children children, object? key) : ContextElement(context, children, key)
{
    /// <summary>What Use() returns below it.</summary>
    public T Value { get; } = value;
    internal override object? Shown => Value;
    /// <inheritdoc/>
    public override bool HasSameValue(ContextElement other) =>
        other is ContextElement<T> same && EqualityComparer<T>.Default.Equals(Value, same.Value);
}
