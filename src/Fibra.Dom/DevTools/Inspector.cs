namespace Fibra;

/// <summary>Remembers the last render of each component of a root, for DevTools.</summary>
/// <param name="onCommit">Called when the page has changed.</param>
internal sealed class Inspector(Action onCommit)
{
    /// <summary>The renders that aren't on the page yet.</summary>
    private readonly Dictionary<Fiber, Unfinished> _unfinished = [];

    /// <summary>The number of the last commit with a render in it.</summary>
    public int Commit { get; private set; }

    private sealed record Unfinished(Dictionary<Fiber, Unfinished> All, Fiber Fiber, ComponentRender Render, int Count) : IDiscardable
    {
        /// <summary>The transition that it's a part of starts over.</summary>
        public void Discard() => All.Remove(Fiber);
    }

    /// <summary>A component has rendered, or stopped to wait for its data.</summary>
    /// <param name="isOwn">Whether its state, data or contexts asked for it.</param>
    /// <param name="isForAll">Whether everything renders.</param>
    public void Rendered(Fiber fiber, ComponentElement element, bool isOwn, bool isForAll)
    {
        if (element.ComponentType == typeof(Fragment)) return;
        // Several renders can come before a commit, when something outside every Suspense waits.
        var last = _unfinished.GetValueOrDefault(fiber);
        var render = ComponentRender.Of(fiber, element, isOwn || last?.Render.IsOwn == true, isForAll);
        var unfinished = new Unfinished(_unfinished, fiber, render, (last?.Count ?? 0) + 1);
        _unfinished[fiber] = unfinished;
        Journal.Current?.AddCreated(unfinished);
    }

    /// <summary>The page shows what has rendered.</summary>
    public void Committed()
    {
        var renders = _unfinished.Values.Where(render => !render.Fiber.IsRemoved).ToList();
        if (renders.Count > 0) Commit++;
        // First for all, because it depends on whether what's above has rendered before.
        foreach (var (_, fiber, _, _) in renders) InfoOf(fiber).Source = SourceAbove(fiber);
        foreach (var (_, fiber, render, count) in renders)
        {
            var info = InfoOf(fiber);
            (info.Previous, info.Last, info.Commit) = (info.Last, render, Commit);
            info.Count += count;
        }
        _unfinished.Clear();
        onCommit();
    }

    public static RenderInfo InfoOf(Fiber fiber) => fiber.Info ??= new();

    /// <summary>The component that made this one render.</summary>
    private Fiber? SourceAbove(Fiber fiber)
    {
        for (var parent = fiber.Parent; parent is not null; parent = parent.Parent)
            if (_unfinished.TryGetValue(parent, out var above) && (above.Render.IsOwn || parent.Info?.Last is null)) return parent;
        return null;
    }
}
