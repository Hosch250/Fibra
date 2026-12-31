using System.Collections.Concurrent;
using System.Globalization;

namespace Fibra;

/// <summary>Finds what DevTools shows in the tree of fibers: components, contexts and boundaries, but no elements.</summary>
internal static class InspectedTree
{
    /// <summary>From top to bottom. In a loop and not by recursion, which takes longer in an app with thousands of rows.</summary>
    public static IEnumerable<(Fiber Fiber, int Depth)> Below(Fiber tree)
    {
        var (fiber, depth) = (tree, 0);
        while (true)
        {
            if (fiber.Child is { } child)
            {
                if (fiber != tree && IsShown(fiber)) depth++;
                fiber = child;
            }
            else
            {
                while (fiber != tree && fiber.Sibling is null)
                {
                    fiber = fiber.Parent!;
                    if (fiber != tree && IsShown(fiber)) depth--;
                }
                if (fiber == tree) yield break;
                fiber = fiber.Sibling!;
            }
            if (IsShown(fiber)) yield return (fiber, depth);
        }
    }

    public static Fiber? Find(Fiber tree, int id) => Below(tree).FirstOrDefault(item => item.Fiber.Info?.Id == id).Fiber;

    /// <summary>The component that an element belongs to.</summary>
    public static Fiber? ComponentOf(Fiber element)
    {
        for (var fiber = element.Parent; fiber is not null; fiber = fiber.Parent)
            if (fiber.Kind == FiberKind.Component && IsShown(fiber)) return fiber;
        return null;
    }

    private static readonly ConcurrentDictionary<object, string> Names = [];

    /// <summary>Each name is only made once, because there can be thousands of rows with the same.</summary>
    public static string NameOf(Fiber fiber)
    {
        var type = fiber.Kind is FiberKind.Component or FiberKind.Context ? fiber.Type! : fiber.Kind;
        return Names.GetOrAdd(type, ComponentNames.Of);
    }

    public static string? KeyOf(Fiber fiber) => fiber.Key switch
    {
        null => null,
        int number => number.ToString(CultureInfo.InvariantCulture),
        var key => ShownValue.Of(key).Text,
    };

    /// <summary>The outermost DOM nodes of a component.</summary>
    public static IEnumerable<int> NodesOf(Fiber fiber)
    {
        if (fiber.Kind is FiberKind.Host or FiberKind.Text) return fiber.IsMounted ? [fiber.NodeId] : [];
        return ChildrenOf(fiber).SelectMany(NodesOf);
    }

    private static IEnumerable<Fiber> ChildrenOf(Fiber fiber)
    {
        for (var child = fiber.Child; child is not null; child = child.Sibling) yield return child;
    }

    private static bool IsShown(Fiber fiber) => fiber.Kind switch
    {
        FiberKind.Component => (Type)fiber.Type! != typeof(Fragment),
        FiberKind.Context or FiberKind.ErrorBoundary or FiberKind.Suspense => true,
        _ => false,
    };
}
