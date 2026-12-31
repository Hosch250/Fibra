using System.Diagnostics;

namespace Fibra;

/// <summary>Remembers the last render of each component of a root, for DevTools.</summary>
/// <param name="onCommit">Called when the page has changed.</param>
internal sealed class Inspector(Action onCommit)
{
    /// <summary>The renders that aren't on the page yet.</summary>
    private readonly Dictionary<Fiber, Unfinished> _unfinished = [];
    private int _order;

    /// <summary>The root's number in the browser.</summary>
    public int Root { get; init; }
    /// <summary>The number of the last commit with a render in it.</summary>
    public int Commit { get; private set; }

    /// <summary>Where the renders go while someone records them.</summary>
    public Recording? Recording
    {
        get;
        set
        {
            field = value;
            Triggers = value is null ? null : new();
        }
    }
    /// <summary>What asked for the renders to come. Only while someone records.</summary>
    public UpdateTriggers? Triggers { get; private set; }
    /// <summary>What has rendered since the panel last asked. Null when it doesn't highlight renders.</summary>
    public Highlights? Highlights { get; set; }

    private sealed record Unfinished(Dictionary<Fiber, Unfinished> All, Fiber Fiber, ComponentRender Render, int Count, int Order) : IDiscardable
    {
        /// <summary>The transition that it's a part of starts over.</summary>
        public void Discard() => All.Remove(Fiber);
    }

    /// <summary>When a render starts, for <see cref="Rendered"/>. 0 when nobody wants to know.</summary>
    public long StartTimer() => Recording is null ? 0 : Stopwatch.GetTimestamp();

    /// <summary>A component has rendered, or stopped to wait for its data.</summary>
    /// <param name="isOwn">Whether its state, data or contexts asked for it.</param>
    /// <param name="isForAll">Whether everything renders.</param>
    /// <param name="start">From <see cref="StartTimer"/>.</param>
    public void Rendered(Fiber fiber, ComponentElement element, bool isOwn, bool isForAll, long start)
    {
        var time = start == 0 ? TimeSpan.Zero : Stopwatch.GetElapsedTime(start);
        if (element.ComponentType == typeof(Fragment)) return;
        // Several renders can come before a commit, when something outside every Suspense waits.
        var last = _unfinished.GetValueOrDefault(fiber);
        var render = ComponentRender.Of(fiber, element, isOwn || last?.Render.IsOwn == true, isForAll, time + (last?.Render.Time ?? TimeSpan.Zero));
        var unfinished = new Unfinished(_unfinished, fiber, render, (last?.Count ?? 0) + 1, _order++);
        _unfinished[fiber] = unfinished;
        Journal.Current?.AddCreated(unfinished);
    }

    /// <summary>The page shows what has rendered.</summary>
    /// <param name="lane">The transition that rendered it, if one did.</param>
    public void Committed(TransitionLane? lane)
    {
        var trigger = Triggers?.Take(lane);
        var renders = TakeRenders();
        if (renders.Count > 0)
        {
            Commit++;
            foreach (var (fiber, render) in renders) InfoOf(fiber).Add(render, Commit);
            Recording?.Add(Root, trigger ?? UpdateTriggers.Unknown, renders);
            Highlights?.Add(renders);
        }
        onCommit();
    }

    private List<RecordedRender> TakeRenders()
    {
        var unfinished = _unfinished.Values.Where(render => !render.Fiber.IsRemoved);
        // After a transition has started over, the dictionary isn't in order anymore.
        if (Recording is not null || Highlights is not null) unfinished = unfinished.OrderBy(render => render.Order);
        // All before the first is added to its RenderInfo, because it depends on whether what's above has rendered before.
        var renders = unfinished
            .Select(render => new RecordedRender(render.Fiber, new(render.Render, render.Fiber.Info?.Last?.Now, SourceAbove(render.Fiber), render.Count)))
            .ToList();
        _unfinished.Clear();
        return renders;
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
