namespace Fibra;

/// <summary>What warnings call a component or an element.</summary>
internal static class ComponentNames
{
    /// <param name="type">A component's type, or a tag.</param>
    public static string Of(object type)
    {
        if (type is not Type { Name: var name }) return type.ToString()!;
        name = name.Split('`')[0];
        // The body of a [Lazy] component can be in a class of its own.
        return name.StartsWith("__", StringComparison.Ordinal) && name.EndsWith("Code", StringComparison.Ordinal) ? name[2..^4] : name;
    }
}
