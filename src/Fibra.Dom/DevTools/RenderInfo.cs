namespace Fibra;

/// <summary>What DevTools knows about one place in the tree.</summary>
internal sealed class RenderInfo
{
    private static int _lastId;

    public int Id { get; } = Interlocked.Increment(ref _lastId);
    /// <summary>What the panel made of the component's element, with other props. Of no use once the fiber has another one.</summary>
    public ComponentElement? Changed { get; set; }
    /// <summary>How many of its renders have reached the page.</summary>
    public int Count { get; private set; }
    /// <summary>The last one that did. Only components have it.</summary>
    public ShownRender? Last { get; private set; }
    /// <summary>The commit that brought it to the page.</summary>
    public int Commit { get; private set; }

    public void Add(ShownRender render, int commit)
    {
        (Last, Commit) = (render, commit);
        Count += render.Count;
    }
}

/// <summary>A render that has reached the page, with what explains it.</summary>
/// <param name="Before">The one that the page showed until then.</param>
/// <param name="Source">What's above it and rendered for a reason of its own at the same time. Null for the app itself.</param>
/// <param name="Count">More than 1 when it had to render again before the page could show it.</param>
internal sealed record ShownRender(ComponentRender Now, ComponentRender? Before, Fiber? Source, int Count);

/// <summary>What a component had to go on in one render.</summary>
/// <param name="IsOwn">Whether its state, data or contexts asked for it, and not only what's above it.</param>
/// <param name="IsForAll">Whether everything had to render, after hot reload or for another language.</param>
/// <param name="Time">How long its code took, without the components in it. Only measured while someone records.</param>
internal sealed record ComponentRender(
    ComponentElement Element, IReadOnlyList<object?> Hooks, IReadOnlyDictionary<Type, object?> Contexts, bool IsOwn, bool IsForAll, TimeSpan Time)
{
    private static readonly Dictionary<Type, object?> NoContexts = [];

    public static ComponentRender Of(Fiber fiber, ComponentElement element, bool isOwn, bool isForAll, TimeSpan time) => new(
        element,
        [.. HookList.CellsOf(fiber).Select(cell => cell is IInspectable hook ? hook.Shown : cell)],
        fiber.ContextsRead is null ? NoContexts : fiber.ContextsRead.ToDictionary(context => context, context => ContextValue.For(fiber, context)),
        isOwn, isForAll, time);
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
