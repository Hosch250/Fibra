namespace Fibra;

internal enum FiberKind { Root, Component, Host, Text, Fragment, Context, ErrorBoundary, Suspense, SuspenseContent, Portal, Lazy }

/// <summary>What rendering changes in a fiber, and a transition may have to take back.</summary>
internal struct FiberState
{
    public Fiber? Child, Sibling;
    public int Index;
    public object? Pending, Rendered;
    public bool IsDirty, HasDirtyDescendant, NeedsPlacement, NeedsUpdate, HasWorkBelow, IsRemoved, IsSuspended;
    public Deletion? Deletions;
    public List<object>? Cells;
    public HashSet<Type>? ContextsRead;
}

/// <summary>A mounted child that is no longer rendered, and those before it.</summary>
internal sealed record Deletion(Fiber Fiber, Deletion? Previous);

/// <summary>
/// One place in the rendered tree. Unlike React's, a fiber is changed in place. A transition keeps the old state in its
/// <see cref="Journal"/>. What still has to reach the DOM is kept in flags until the commit, so a commit can also be
/// held back (Suspense).
/// </summary>
internal sealed class Fiber : Journaled<FiberState>, IComponentInstance, IDiscardable
{
    public Fiber(Root root, FiberKind kind, object? type, object? key, Fiber? parent) : base(default)
    {
        (Root, Kind, Type, Key, Parent) = (root, kind, type, key, parent);
        _createdIn = Journal.Current;
        _createdIn?.AddCreated(this);
    }

    /// <summary>The render of a transition that made it, if any.</summary>
    private readonly Journal? _createdIn;

    public Root Root { get; }
    public FiberKind Kind { get; }
    /// <summary>What must stay the same for the fiber to be kept: the tag, the component type and so on.</summary>
    public object? Type { get; }
    public object? Key { get; }

    public Fiber? Parent { get; }

    // The setters look first, because Edit costs more than reading, and most of the time nothing changes.
    public Fiber? Child { get => State.Child; set { if (!ReferenceEquals(State.Child, value)) Edit().Child = value; } }
    public Fiber? Sibling { get => State.Sibling; set { if (!ReferenceEquals(State.Sibling, value)) Edit().Sibling = value; } }
    /// <summary>The position in the parent's list, counting children that render nothing.</summary>
    public int Index { get => State.Index; set { if (State.Index != value) Edit().Index = value; } }

    /// <summary>What to render: an Element, a list of nodes or a string.</summary>
    public object? Pending { get => State.Pending; set { if (!ReferenceEquals(State.Pending, value)) Edit().Pending = value; } }
    /// <summary>What was rendered last.</summary>
    public object? Rendered { get => State.Rendered; set { if (!ReferenceEquals(State.Rendered, value)) Edit().Rendered = value; } }

    // Set by updates, cleared by rendering.
    public bool IsDirty { get => State.IsDirty; set { if (State.IsDirty != value) Edit().IsDirty = value; } }
    public bool HasDirtyDescendant { get => State.HasDirtyDescendant; set { if (State.HasDirtyDescendant != value) Edit().HasDirtyDescendant = value; } }

    // Set by rendering, cleared by the commit.
    public bool NeedsPlacement { get => State.NeedsPlacement; set { if (State.NeedsPlacement != value) Edit().NeedsPlacement = value; } }
    public bool NeedsUpdate { get => State.NeedsUpdate; set { if (State.NeedsUpdate != value) Edit().NeedsUpdate = value; } }
    public bool HasWorkBelow { get => State.HasWorkBelow; set { if (State.HasWorkBelow != value) Edit().HasWorkBelow = value; } }
    /// <summary>Mounted children that are no longer rendered.</summary>
    public IEnumerable<Fiber> Deletions
    {
        get
        {
            // Removing a subtree asks each of its fibers, and few have any.
            if (!HasDeletions) return [];
            var fibers = new List<Fiber>();
            for (var deletion = State.Deletions; deletion is not null; deletion = deletion.Previous) fibers.Add(deletion.Fiber);
            fibers.Reverse();
            return fibers;
        }
    }
    public bool HasDeletions => State.Deletions is not null;
    /// <summary>Whether the commit has something to do here or below. Reads the state once, because all siblings of a change are asked.</summary>
    public bool HasWork
    {
        get
        {
            ref readonly var state = ref State;
            return state.NeedsPlacement || state.NeedsUpdate || state.HasWorkBelow || state.Deletions is not null;
        }
    }
    /// <summary>Whether rendering has something to do here or below. Reads the state once too.</summary>
    public bool NeedsRender
    {
        get
        {
            ref readonly var state = ref State;
            return state.IsDirty || state.HasDirtyDescendant || !ReferenceEquals(state.Pending, state.Rendered);
        }
    }

    /// <summary>Whether it's on the page.</summary>
    public bool IsMounted { get; set; }
    /// <summary>Whether it's gone from the tree for good. Its state setters then do nothing.</summary>
    public bool IsRemoved { get => State.IsRemoved; private set => Edit().IsRemoved = value; }

    // Components.
    public List<object>? Cells { get => State.Cells; set => Edit().Cells = value; }
    public HashSet<Type>? ContextsRead { get => State.ContextsRead; set { if (!ReferenceEquals(State.ContextsRead, value)) Edit().ContextsRead = value; } }

    /// <summary>Whether it has rendered to its end, and so has all of its hooks.</summary>
    public bool HasAllHooks { get; set; }
    /// <summary>Whether it waits for its data. What it rendered last is still below it.</summary>
    public bool IsSuspended { get => State.IsSuspended; set { if (State.IsSuspended != value) Edit().IsSuspended = value; } }
    /// <summary>The one that its hooks had on the first render. Only known where hot reload is possible.</summary>
    public string? HookSignature { get; set; }
    /// <summary>Whether hot reload changed its hooks, so that a new fiber must take its place.</summary>
    public bool IsOutdated { get; set; }

    /// <summary>What DevTools knows about it, if it looked.</summary>
    public RenderInfo? Info { get; set; }

    // Elements, text and portals.
    /// <summary>The DOM node, or a portal's target. 0 until mounted.</summary>
    public int NodeId { get; set; }
    public bool IsSvg { get; set; }
    public string Tag => (string)Type!;
    /// <summary>The props that the DOM node has now.</summary>
    public Html.ElementProps? CommittedProps { get; set; }
    /// <summary>Whether its ref must be set once the commit's DOM operations are done.</summary>
    public bool NeedsRef { get; set; }
    /// <summary>Tells the ref that the element is gone. Null when nothing has to.</summary>
    public Action? DetachRef { get; set; }

    /// <summary>What UseFormStatus reads. Only for forms, once it's needed.</summary>
    public FormState? Form { get; set; }
    public BoundaryState? Boundary { get; set; }
    public SuspenseState? Suspense { get; set; }
    /// <summary>A lazy component's code.</summary>
    public Task? Loading { get; set; }

    public IEnumerable<EffectCell> Effects => Cells is { Count: > 0 } cells ? cells.OfType<EffectCell>() : [];
    /// <summary>A loop and not LINQ, because this runs for every component that renders.</summary>
    public bool HasPendingEffects
    {
        get
        {
            if (Cells is not { } cells) return false;
            foreach (var cell in cells)
                if (cell is EffectCell { IsPending: true }) return true;
            return false;
        }
    }

    public TransitionLane? BeginUpdate() => Root.BeginUpdate(this);
    public void RequestUpdate() => Root.RequestUpdate(this);
    public void RequestTransition(TransitionLane lane, Action? finish) => Root.RequestTransition(this, lane, finish);
    public void ReportError(Exception error)
    {
        if (error is not ComponentGoneException) Root.CaptureError(this, error);
    }
    public void ReportUnhandled(Exception error) => Root.ReportUnhandled(error);
    public void AfterCommit(Action action) => Root.AfterCommit(action);
    public void ContinueAfterLoading(Task data) => Root.ContinueAfterLoading(this, data);

    T IComponentInstance.Keep<T>(Func<T> create)
    {
        if (_createdIn is null || _createdIn != Journal.Current) return create();
        var kept = _createdIn.Lane.Kept;
        var place = (PlaceIn(_createdIn), Cells!.Count);
        if (kept.GetValueOrDefault(place) is T cell) return cell;
        cell = create();
        kept[place] = cell;
        return cell;
    }

    private sealed record Place(object Parent, FiberKind Kind, object? Type, object? Key, int Index);

    /// <summary>Equal for the fibers that two renders of a transition make in the same place.</summary>
    private object PlaceIn(Journal journal) =>
        _createdIn == journal ? new Place(Parent!.PlaceIn(journal), Kind, Type, Key, Key is null ? Index : 0) : this;

    /// <summary>Flags the ancestors, so that rendering finds this fiber.</summary>
    public void MarkDirty()
    {
        IsDirty = true;
        for (var fiber = Parent; fiber is { HasDirtyDescendant: false }; fiber = fiber.Parent) fiber.HasDirtyDescendant = true;
    }

    public void AddDeletion(Fiber child) => Edit().Deletions = new(child, State.Deletions);
    public void ClearDeletions()
    {
        if (HasDeletions) Edit().Deletions = null;
    }

    public void MarkRemoved()
    {
        IsRemoved = true;
        if (Cells is { } cells)
            foreach (var cell in cells)
                if (cell is LoadingCell loading) AfterCommit(loading.Stop);
        for (var child = Child; child is not null; child = child.Sibling) child.MarkRemoved();
    }

    /// <summary>
    /// Makes a removed subtree fit to be rendered again, with the state it had. To the commit it's new, because its DOM nodes
    /// are gone and its effects are cleaned up. Only for what a commit has unmounted.
    /// </summary>
    public void Revive()
    {
        (IsRemoved, NodeId, CommittedProps, NeedsPlacement) = (false, 0, null, true);
        ClearDeletions();
        // One that failed on its first render has only some of its hooks.
        IsOutdated = Kind == FiberKind.Component && !HasAllHooks;
        foreach (IHasDeps effect in Effects) effect.ForgetDeps();
        if (Suspense is { } suspense) suspense.IsHidden = false;
        for (var child = Child; child is not null; child = child.Sibling) child.Revive();
    }

    void IDiscardable.Discard() => IsRemoved = true;
}

/// <summary>An ErrorBoundary's state.</summary>
internal sealed class BoundaryState() : Journaled<(Exception? Error, bool ShowsFallback, Fiber? Failed)>(default)
{
    public Exception? Error { get => State.Error; set => Edit().Error = value; }
    public bool ShowsFallback { get => State.ShowsFallback; set => Edit().ShowsFallback = value; }
    /// <summary>The first child of the content that failed. Only kept where hot reload can correct the error.</summary>
    public Fiber? Failed { get => State.Failed; set => Edit().Failed = value; }
}

/// <summary>The state of a Suspense or, for components outside any, of the root.</summary>
internal sealed class SuspenseState() : Journaled<(Fiber[]? Waiting, bool _)>(default)
{
    private Fiber[] Waiting => State.Waiting ?? [];

    /// <summary>Whether a component below still waits for its code or data. The content is then rendered but not committed.</summary>
    public bool IsWaiting => Waiting.Any(fiber => !fiber.IsRemoved);

    /// <summary>Whether content that was already on the page is hidden behind the fallback.</summary>
    public bool IsHidden { get; set; }

    public void Wait(Fiber component)
    {
        if (!Waiting.Contains(component)) Edit().Waiting = [.. Waiting.Where(fiber => !fiber.IsRemoved), component];
    }

    public void Continue(Fiber component)
    {
        if (Waiting.Contains(component)) Edit().Waiting = [.. Waiting.Where(fiber => fiber != component)];
    }
}
