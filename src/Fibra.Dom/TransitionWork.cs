namespace Fibra;

/// <summary>
/// Renders what transitions changed, one lane after another, in slices between which the browser can do other things.
/// When something urgent changes, the render so far is thrown away and starts over after it.
/// </summary>
internal sealed class TransitionWork(TreeRenderer renderer, IDomHost host)
{
    /// <summary>Short enough that the page still answers at once.</summary>
    private static readonly TimeSpan Slice = TimeSpan.FromMilliseconds(5);
    /// <summary>After this, it renders without pauses, or a page that always changes would never show it.</summary>
    private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(5);

    /// <summary>Those that aren't on the page yet, in their order.</summary>
    private readonly List<TransitionLane> _lanes = [];
    /// <summary>The components that the current lane renders.</summary>
    private readonly HashSet<IComponentInstance> _rendering = [];
    private Journal? _journal;

    /// <summary>What to do once the current render is on the page.</summary>
    public List<Action> AfterCommit { get; } = [];

    public bool IsScheduled { get; set; }
    /// <summary>Whether there's an unfinished render. Then nothing urgent is waiting, because that would have discarded it.</summary>
    public bool HasStarted => _journal is not null;
    public bool CanRender => HasStarted || Next is not null;
    public bool IsAnyBlocked => _lanes.Exists(lane => lane.IsBlocked);
    private bool IsRenderingNow => _journal is not null && Journal.Current == _journal;
    private TransitionLane? Next => _lanes.Find(lane => !lane.IsBlocked);

    /// <summary>The lane for what a source changes: the one that it still has here, or a new one.</summary>
    public TransitionLane LaneOf(object source) => _lanes.Find(lane => lane.IsFrom(source)) ?? new(source);

    public void Add(TransitionLane lane, Fiber fiber, Action? finish)
    {
        _lanes.RemoveAll(other => other.Actual != other);
        if (!_lanes.Contains(lane)) _lanes.Add(lane);
        // Other lanes don't see the change, so their render can go on.
        if (_journal?.Lane == lane) Discard();
        lane.Components.Add(fiber);
        if (finish is not null) lane.Finish.Add(finish);
        lane.IsBlocked = false;
    }

    /// <summary>Goes on with those that wait for some code or data, now that it's there.</summary>
    public void Continue(Task loaded)
    {
        // An unfinished render that found it missing would still wait for it.
        if (_journal?.Lane.Missing.Contains(loaded) == true) Discard();
        Retry(lane => lane.Missing.Contains(loaded));
    }

    /// <summary>Tries those again that may not have to wait anymore, now that the page shows other renders of these fibers.</summary>
    public void RetryAfter(HashSet<object>? changed)
    {
        if (changed is not null) Retry(lane => lane.HasSeen(changed));
    }

    public void RetryAll() => Retry(_ => true);

    private void Retry(Predicate<TransitionLane> mayGoOn)
    {
        foreach (var lane in _lanes)
            if (lane.IsBlocked && mayGoOn(lane)) lane.IsBlocked = false;
        Schedule();
    }

    public void Schedule()
    {
        if (IsScheduled || !CanRender) return;
        IsScheduled = true;
        host.ScheduleTransition();
    }

    /// <summary>Hides the unfinished render from the app's code, which is about to run.</summary>
    public void Park()
    {
        if (!IsRenderingNow) _journal?.Park();
    }

    /// <summary>Throws the unfinished render away, because the tree is about to change.</summary>
    public void Discard()
    {
        if (_journal is null || IsRenderingNow) return;
        _journal.Lane.Components.UnionWith(_rendering);
        _journal.Discard();
        _journal = null;
        AfterCommit.Clear();
        _rendering.Clear();
    }

    /// <summary>Renders for a while. Returns whether the result can go to the page.</summary>
    public bool Render()
    {
        var isNew = _journal is null;
        _journal ??= new(Next!);
        _journal.Resume();
        Journal.Current = _journal;
        var lane = _journal.Lane;
        bool isDone;
        try
        {
            if (isNew) Start(lane);
            var now = host.Now;
            lane.Start ??= now;
            var isLate = now - lane.Start > MaxDelay;
            isDone = renderer.Run(isLate ? null : () => host.Now - now >= Slice);
        }
        finally { Journal.Current = null; }
        if (!_journal.Lane.HasGrown) return isDone;
        // A component set state that another transition has set too. What it rendered before didn't know about that one.
        Discard();
        return false;
    }

    private void Start(TransitionLane lane)
    {
        lane.HasGrown = false;
        lane.Missing.Clear();
        lane.Seen.Clear();
        _rendering.UnionWith(lane.Components);
        lane.Components.Clear();
        _rendering.RemoveWhere(component => ((Fiber)component).IsRemoved);
        foreach (var component in _rendering) ((Fiber)component).MarkDirty();
        renderer.Start(all: false, keepChanged: IsAnyBlocked);
    }

    /// <summary>Drops the finished render. The page stays as it is until what's missing has loaded, and other lanes go on.</summary>
    public void Block()
    {
        var lane = _journal!.Lane;
        lane.Seen.UnionWith(_journal.Changed);
        Discard();
        // Something can have arrived while the rest rendered.
        lane.IsBlocked = !lane.Missing.Any(load => load.IsCompleted);
        lane.Start = null;
    }

    /// <summary>Makes the finished render the current state, and returns the transitions that it was for.</summary>
    public TransitionLane Finish()
    {
        var lane = _journal!.Lane;
        _journal.Forget();
        _journal = null;
        _rendering.Clear();
        lane.Start = null;
        lane.Loads.Clear();
        // Components can have asked for another render during this one.
        if (lane.Components.Count == 0) _lanes.Remove(lane);
        // The other cells belong to components that are on the page now.
        foreach (var cell in lane.Kept.Values.Where(cell => ((Fiber)cell.Component).IsRemoved)) cell.Stop();
        lane.Kept.Clear();
        foreach (var finish in lane.Finish) finish();
        lane.Finish.Clear();
        return lane;
    }

    /// <summary>Drops all transitions and cancels what they load, because the root is gone.</summary>
    public void End()
    {
        Discard();
        foreach (var cell in _lanes.SelectMany(lane => lane.Kept.Values)) cell.Stop();
        _lanes.Clear();
    }

    /// <summary>
    /// Loads a lazy component's code. A transition that waited for it renders the component as a new one, which must not
    /// load failed code again and again.
    /// </summary>
    public Task Load(LazyAssembly assembly)
    {
        if (!IsRenderingNow) return assembly.LoadAsync();
        var loads = _journal!.Lane.Loads;
        if (!loads.TryGetValue(assembly, out var load)) loads[assembly] = load = assembly.LoadAsync();
        return load;
    }
}
