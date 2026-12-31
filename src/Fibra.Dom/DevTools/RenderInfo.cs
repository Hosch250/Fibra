namespace Fibra;

/// <summary>What DevTools knows about one place in the tree.</summary>
internal sealed class RenderInfo
{
    private static int _lastId;

    public int Id { get; } = Interlocked.Increment(ref _lastId);
    /// <summary>How many of its renders have reached the page.</summary>
    public int Count { get; set; }
    /// <summary>The last one that did, and the one before it. Only components have them.</summary>
    public ComponentRender? Last { get; set; }
    public ComponentRender? Previous { get; set; }
    /// <summary>What's above it and rendered for a reason of its own at the same time. Null for the app itself.</summary>
    public Fiber? Source { get; set; }
    /// <summary>The commit that brought it to the page.</summary>
    public int Commit { get; set; }
}

/// <summary>What a component had to go on in one render.</summary>
/// <param name="IsOwn">Whether its state, data or contexts asked for it, and not only what's above it.</param>
/// <param name="IsForAll">Whether everything had to render, after hot reload or for another language.</param>
internal sealed record ComponentRender(
    ComponentElement Element, IReadOnlyList<object?> Hooks, IReadOnlyDictionary<Type, object?> Contexts, bool IsOwn, bool IsForAll)
{
    private static readonly Dictionary<Type, object?> NoContexts = [];

    public static ComponentRender Of(Fiber fiber, ComponentElement element, bool isOwn, bool isForAll) => new(
        element,
        [.. HookList.CellsOf(fiber).Select(cell => cell is IInspectable hook ? hook.Shown : cell)],
        fiber.ContextsRead is null ? NoContexts : fiber.ContextsRead.ToDictionary(context => context, context => ContextValue.For(fiber, context)),
        isOwn, isForAll);
}

/// <summary>A context's value for one component.</summary>
internal static class ContextValue
{
    /// <summary>The nearest one, or <see cref="Default"/> when nothing provides it.</summary>
    public static object? For(Fiber fiber, Type context)
    {
        for (var parent = fiber.Parent; parent is not null; parent = parent.Parent)
            if (parent.Kind == FiberKind.Context && (Type)parent.Type! == context) return ((ContextElement)parent.Pending!).Shown;
        return Default;
    }

    /// <summary>Only the code that reads a context knows its default.</summary>
    public static object Default { get; } = new();
}
