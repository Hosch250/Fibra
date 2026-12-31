using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Fibra;

/// <summary>Reads the properties of an object by reflection. Trimming breaks that, but it leaves out DevTools too.</summary>
internal static class PropList
{
    /// <summary>A component's props, in the order of its parameters.</summary>
    public static IEnumerable<(string Name, object? Value)> Of(ComponentElement element) =>
        element.Props is { } props ? Of(props) : [];

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Only in development.")]
    public static IEnumerable<(string Name, object? Value)> Of(object owner) => owner.GetType()
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(property => property.CanRead && property.GetIndexParameters().Length == 0)
        .Select(property => (property.Name, Read(property, owner)));

    /// <summary>The app's own code can throw.</summary>
    private static object? Read(PropertyInfo property, object owner)
    {
        try { return property.GetValue(owner); }
        catch (TargetInvocationException error) { return error.InnerException; }
    }
}
