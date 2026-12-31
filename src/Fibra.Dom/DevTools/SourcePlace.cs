using System.Reflection;

namespace Fibra;

/// <summary>Where the code of components is. The compiler writes it into each, except in Release builds.</summary>
internal static class SourcePlace
{
    /// <summary>The line counts from 1. Null for what isn't a component, and for those in packages.</summary>
    public static (string Path, int Line)? Of(Fiber fiber) =>
        fiber is { Kind: FiberKind.Component, Type: Type component }
            ? component.GetProperty("__Place", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as (string, int)?
            : null;
}
