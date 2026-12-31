using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Fibra;

/// <summary>A property of an object, with its value.</summary>
internal sealed record Prop(string Name, object? Value, PropertyInfo Property);

/// <summary>Reads the properties of an object by reflection. Trimming breaks that, but it leaves out DevTools too.</summary>
internal static class PropList
{
    /// <summary>A component's props, in the order of its parameters.</summary>
    public static IEnumerable<Prop> Of(ComponentElement element) => element.Props is { } props ? Of(props) : [];

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Only in development.")]
    public static IEnumerable<Prop> Of(object owner) => owner.GetType()
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(property => property.CanRead && property.GetIndexParameters().Length == 0)
        .Select(property => new Prop(property.Name, Read(property, owner), property));

    /// <summary>The same element, but with another value for one prop.</summary>
    public static ComponentElement Change(ComponentElement element, Prop prop, object? value)
    {
        // What "with" does. The props are immutable, and others can have the same.
        var props = Clone.Invoke(element.Props, null)!;
        prop.Property.SetValue(props, value);
        return element.With(props);
    }

    private static MethodInfo Clone { get; } = typeof(object).GetMethod(nameof(MemberwiseClone), BindingFlags.NonPublic | BindingFlags.Instance)!;

    /// <summary>The app's own code can throw.</summary>
    private static object? Read(PropertyInfo property, object owner)
    {
        try { return property.GetValue(owner); }
        catch (TargetInvocationException error) { return error.InnerException; }
    }
}
