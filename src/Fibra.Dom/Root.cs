using Fibra.Browser;

namespace Fibra;

/// <summary>A tree of components in one place on the page: schedules rendering, commits and effects (spec 7).</summary>
public sealed partial class Root
{
    private const int MaxNestedUpdates = 50;

    private readonly IDomHost _host;
    private readonly DomBuffer _buffer = new();
    private readonly EffectQueue _effects;
    private readonly EndlessEffectWarning _endlessEffects;
    private readonly TreeRenderer _renderer;
    private readonly TransitionWork _transition;
    private readonly Committer _committer;
    private readonly EventDispatcher _events;
    private readonly FormSubmitter _forms;
    private readonly Fiber _tree;
    private readonly List<Action> _afterCommit = [];
    private readonly HashSet<Fiber> _formsToReset = [];

    private bool _renderAll;
    private bool _isFlushing;
    private bool _isBatching;
    private bool _isFlushScheduled;
    /// <summary>Whether the page doesn't show the last renders, because something outside every Suspense waits.</summary>
    private bool _isHeldBack;
    private bool _hasWarnedAboutSuspense;
    private Exception? _failure;
    private static int _lastId;

    internal Root(IDomHost host)
    {
        _host = host;
        _effects = new(this);
        _endlessEffects = new(this);
        _tree = new(this, FiberKind.Root, null, null, null) { Pending = Array.Empty<Node?>() };
        _renderer = new(this, _tree);
        _transition = new(_renderer, host);
        _committer = new(this, _buffer, _effects);
        _events = new(this);
        _forms = new(this);
        MissingKeys = new(this);
        Culture.Changed += OnCultureChanged;
    }

    /// <summary>Raised for exceptions in event handlers and cancelled effects, and for others that no ErrorBoundary caught.</summary>
    public event Action<Exception>? UnhandledError;

    /// <summary>For components outside every Suspense.</summary>
    internal SuspenseState Suspense { get; } = new();
    internal MissingKeyWarnings MissingKeys { get; }

    /// <inheritdoc cref="IComponentInstance.BeginUpdate"/>
    internal TransitionLane? BeginUpdate(Fiber fiber)
    {
        if (Journal.Current is { } journal) return journal.Lane;
        _transition.Park();
        // It never renders again, so its state must not tie transitions together.
        if (fiber.IsRemoved) return null;
        return TransitionScope.Current is { } action ? _transition.LaneOf(action.Source) : null;
    }

    internal void RequestUpdate(Fiber fiber)
    {
        _transition.Park();
        if (fiber.IsRemoved) return;
        if (_renderer.IsRendering(fiber))
        {
            fiber.IsDirty = true; // HookDispatcher renders it again right away
            return;
        }
        if (_effects.IsRunning) _endlessEffects.Updated(fiber);
        if (DevTools.IsSupported) Inspector?.Triggers?.Add(fiber, null, _effects.IsRunning);
        _transition.Discard();
        fiber.MarkDirty();
        RequestFlush();
    }

    internal void RequestTransition(Fiber fiber, TransitionLane lane, Action? finish)
    {
        _transition.Park();
        // The render that removed it may still be thrown away.
        if (fiber.IsRemoved && Journal.Current is null) return;
        if (DevTools.IsSupported) Inspector?.Triggers?.Add(fiber, lane, _effects.IsRunning);
        _transition.Add(lane, fiber, finish);
        // A component that sets its own state while it renders in a transition renders again at once.
        if (finish is not null && Journal.Current is not null && _renderer.IsRendering(fiber)) fiber.IsDirty = true;
        if (!_isFlushing) _transition.Schedule();
    }

    /// <summary>Goes on with the transitions that wait for this code or data.</summary>
    internal void ContinueTransitions(Task loaded) => _transition.Continue(loaded);

    /// <summary>Renders the component again if the page waits for its data, and also the transitions that do.</summary>
    internal void ContinueAfterLoading(Fiber fiber, Task data)
    {
        _transition.Park();
        using var cause = DevTools.IsSupported ? Inspector?.Triggers?.DuringLoad(fiber) : null;
        if (fiber.IsSuspended) RequestUpdate(fiber);
        _transition.Continue(data);
    }

    internal Task Load(LazyAssembly assembly) => _transition.Load(assembly);

    private void RequestFlush()
    {
        if (_isFlushing || _isBatching || _isFlushScheduled) return;
        _isFlushScheduled = true;
        _host.ScheduleFlush();
    }

    /// <summary>Runs the waiting effects, and renders what changed.</summary>
    internal void Flush() => Work(() =>
    {
        _isFlushScheduled = false;
        _transition.Park();
        _effects.Flush();
        if (DevelopmentWarnings.AreOn) _endlessEffects.Check();
        RenderChanges();
        ResetForms();
    });

    /// <summary>Renders a part of what a transition changed, and commits once all of it is there.</summary>
    internal void ContinueTransition() => Work(() =>
    {
        _transition.IsScheduled = false;
        if (!_transition.HasStarted || _renderAll)
        {
            _transition.Discard();
            _effects.Flush();
            RenderChanges();
            // A transition keeps a copy of the effects' state, so none may be waiting. This comes back when they have run.
            if (!_effects.IsEmpty) return;
        }

        if (!_transition.CanRender) return;

        var isDone = false;
        try { isDone = _transition.Render(); }
        catch (Exception error) { _failure = error; }
        if (!isDone && _failure is null) return;
        if (_failure is null && (_renderer.WouldHideContent || Suspense.IsWaiting))
        {
            _transition.Block();
            return;
        }

        _afterCommit.AddRange(_transition.AfterCommit);
        _transition.AfterCommit.Clear();
        Commit(_transition.Finish());
        if (_tree.HasDirtyDescendant) _effects.Flush();
        RenderChanges();
        ResetForms();
    });

    private void Work(Action action)
    {
        if (_isFlushing) return;
        _isFlushing = true;
        Culture.Apply();
        try
        {
            // Rendering and effects don't belong to the transition that the caller may be in.
            if (TransitionScope.IsCurrent) TransitionScope.Run(false, action);
            else action();
        }
        finally { _isFlushing = false; }
        if (_isUnmounted) Release();
        if (!_effects.IsEmpty) _host.ScheduleEffects();
        _transition.Schedule();
    }

    private void RenderChanges()
    {
        for (var i = 0; _tree.IsDirty || _tree.HasDirtyDescendant || _renderAll || _failure is not null; i++)
        {
            if (i == MaxNestedUpdates)
                _failure = new InvalidOperationException("A layout effect sets state every time it runs, which never ends. Check its deps.");
            RenderAndCommit();
            // Layout effects can ask for another render. Effects of this one come before it.
            if (_tree.HasDirtyDescendant) _effects.Flush();
        }
    }

    /// <summary>Resets a form once the state that its action set is on the page, because that can change the defaults.</summary>
    internal void ResetForm(Fiber form)
    {
        if (BeginUpdate(form) is { } lane)
        {
            RequestTransition(form, lane, () => _formsToReset.Add(form));
            return;
        }
        _formsToReset.Add(form);
        RequestFlush();
    }

    private void ResetForms()
    {
        foreach (var form in _formsToReset.Where(form => !form.IsRemoved)) _committer.ResetForm(form);
        _formsToReset.Clear();
        SendOperations();
    }

    private void RenderAndCommit()
    {
        _transition.Discard();
        var all = _renderAll;
        _renderAll = false;
        var isReload = HotReload.IsSupported && ApplyEdits();
        try
        {
            if (_failure is null)
            {
                _renderer.Start(all, isReload, _transition.IsAnyBlocked);
                _renderer.Run();
            }
        }
        catch (Exception error) { _failure = error; }
        Commit();
    }

    /// <summary>Also when the code is there already: that's luck, and it always is in development when publishing splits the app.</summary>
    internal void WarnAboutMissingSuspense(string what, string missing)
    {
        if (DevelopmentWarnings.AreOn && !_hasWarnedAboutSuspense) Warn($"A component with {what} rendered without a <Suspense> above it, so nothing changes on the page until its {missing} has loaded.");
        _hasWarnedAboutSuspense = true;
    }

    /// <param name="lane">The transition that has rendered, if one did.</param>
    private void Commit(TransitionLane? lane = null)
    {
        var failure = _failure;
        if (failure is not null) Clear();
        // Without a fallback to show, the page stays as it was until everything is there.
        if (Suspense.IsWaiting)
        {
            _isHeldBack = true;
            return;
        }

        _committer.Commit(_tree);
        if (DevTools.IsSupported) Inspector?.Committed(lane);
        // What a transition waited for may be gone now. After several renders or an error, it isn't known what changed.
        if (_isHeldBack || failure is not null) _transition.RetryAll();
        else _transition.RetryAfter(_renderer.Changed);
        _isHeldBack = false;
        if (failure is not null) ReportUnhandled(failure);
        var callbacks = _afterCommit.ToArray();
        _afterCommit.Clear();
        foreach (var callback in callbacks) callback();
    }

    /// <summary>What React does too when nothing catches an error: an empty page rather than a wrong one.</summary>
    private void Clear()
    {
        _failure = null;
        if (HotReload.IsSupported && _tree.Child is { } failed) _failed = (_tree.Pending!, failed);
        ChildReconciler.RemoveAll(_tree);
        _tree.Pending = _tree.Rendered = Array.Empty<Node?>();
        _tree.IsDirty = _tree.HasDirtyDescendant = false;
    }

    /// <summary>
    /// Sends an exception to the nearest boundary. An error in a fallback goes on to the next one, but not an error from
    /// cleaning up the content that the fallback replaced.
    /// </summary>
    internal void CaptureError(Fiber fiber, Exception error)
    {
        if (_isUnmounted)
        {
            ReportUnhandled(error);
            return;
        }
        _transition.Discard();
        for (var parent = fiber.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is not { Kind: FiberKind.ErrorBoundary, IsRemoved: false, Boundary: { } state }) continue;
            if (state.ShowsFallback && !fiber.IsRemoved) continue;
            state.Error ??= error;
            NotifyBoundary(parent, error);
            parent.MarkDirty();
            RequestFlush();
            return;
        }
        _failure ??= error;
        RequestFlush();
    }

    /// <inheritdoc cref="IComponentInstance.AfterCommit"/>
    internal void AfterCommit(Action action) => (Journal.Current is null ? _afterCommit : _transition.AfterCommit).Add(action);

    /// <summary>Calls the boundary's onError, once the commit is done.</summary>
    internal void NotifyBoundary(Fiber boundary, Exception error) => AfterCommit(() =>
    {
        if (((ErrorBoundary)boundary.Pending!).OnError is not { } onError)
        {
            Warn($"An ErrorBoundary without onError caught an exception. {error}");
            return;
        }
        try { onError(error); }
        catch (Exception second) { ReportUnhandled(second); }
    });

    internal void ReportUnhandled(Exception error)
    {
        if (error is ComponentGoneException) return;
        _host.ReportError(error);
        UnhandledError?.Invoke(error);
    }

    internal void SendOperations()
    {
        if (_buffer.IsEmpty) return;
        // The rest of the commit still has to happen, or its effects and flags would be left for the next one.
        try { _host.Commit(_buffer.Take()); }
        catch (Exception error) { ReportUnhandled(error); }
    }

    internal static string NewId() => $"fibra-{Interlocked.Increment(ref _lastId)}";
    internal void Warn(string message) => _host.Warn(message);
    internal IJsObject GetNode(int id) => _host.GetNode(id);
    internal void RegisterContainer(int id, DomElement element) => _host.RegisterContainer(id, element.Handle);
}
