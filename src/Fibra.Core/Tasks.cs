namespace Fibra;

/// <summary>Ends the render of a component that has to wait. The renderer catches it, and renders the component again later.</summary>
internal sealed class SuspendedException() : Exception("A component waits for its data. Don't catch this: it's how UseTask tells the renderer.");

/// <summary>
/// What a component loads. A transition that has to wait makes its new components again when it goes on, so it keeps
/// their cells, or each try would load again.
/// </summary>
internal abstract class LoadingCell
{
    /// <summary>The component that uses it now.</summary>
    public required IComponentInstance Component { get; set; }

    /// <summary>Cancels what still loads.</summary>
    public abstract void Stop();
}

/// <summary>
/// The state behind UseTask. While a transition loads for new deps, urgent renders still need what the page shows, so
/// there can be more than one load.
/// </summary>
internal sealed class TaskCell<T> : LoadingCell, IHasDeps, IInspectable
{
    /// <summary>How often data may arrive for deps that no render has anymore.</summary>
    private const int MaxWasted = 10;

    private readonly List<Load> _loads = [];
    private int _wasted;
    /// <summary>What the last urgent render read, and the last one of a transition.</summary>
    private Load? _readUrgently, _readInLane;
    /// <summary>What the current render read, for DevTools.</summary>
    private readonly Journaled<(Load? Load, bool _)> _read = new(default);

    /// <param name="lane">The transition that it's for. Null once it's for what the page shows.</param>
    private sealed class Load(Deps deps, TransitionLane? lane)
    {
        public Deps Deps { get; } = deps;
        public TransitionLane? Lane { get; set; } = lane;
        public required CancellationTokenSource Cancellation { get; init; }
        public required Task<T> Task { get; init; }
        public bool IsRead { get; set; }
        /// <summary>The last render of a transition that asked for it.</summary>
        public Journal? AskedIn { get; set; }
    }

    /// <summary>The result for the deps. Ends the render when it isn't there yet.</summary>
    public T Read(Func<CancellationToken, Task<T>> start, Deps deps)
    {
        var lane = Journal.Current?.Lane;
        var load = _loads.Find(load => load.Deps.IsSameAs(deps)) ?? Start(start, deps, lane);
        load.AskedIn = Journal.Current;
        _read.Edit().Load = load;
        if (lane is null) _readUrgently = load;
        else _readInLane = load;
        if (_loads.Count > 1 || load.Lane is not null) Component.AfterCommit(() => Keep(load, lane));
        if (!load.Task.IsCompleted)
        {
            lane?.Missing.Add(load.Task);
            throw new SuspendedException();
        }
        load.IsRead = true;
        _wasted = 0;
        return load.Task.GetAwaiter().GetResult();
    }

    public override void Stop() => Drop(_ => true);
    public void ForgetDeps() => Stop();

    public string Hook => nameof(State.UseTask);
    public object? Shown => _read.State.Load is { Task: { IsCompletedSuccessfully: true, Result: var data } } ? data : NotLoaded.Instance;

    private Load Start(Func<CancellationToken, Task<T>> start, Deps deps, TransitionLane? lane)
    {
        if (_loads.Exists(old => old is { IsRead: false, Task.IsCompleted: true }) && ++_wasted == MaxWasted)
            throw new InvalidOperationException("The deps of a UseTask are different on every render, so it would load forever. Does one of them create a new object each time, such as a list?");
        // What this render has asked for before stays. A new component that then set its own state asks for all of it again
        // on the next try.
        if (lane is not null) Drop(old => old.Lane?.Actual == lane && old.AskedIn != Journal.Current);
        var cancellation = new CancellationTokenSource();
        var load = new Load(deps, lane) { Cancellation = cancellation, Task = Run(start, cancellation.Token) };
        _loads.Add(load);
        if (!load.Task.IsCompleted) ContinueAfter(load);
        return load;
    }

    /// <summary>A function that throws before its first await counts as a task that failed.</summary>
    private static Task<T> Run(Func<CancellationToken, Task<T>> start, CancellationToken token)
    {
        try { return start(token) ?? throw new InvalidOperationException("The function in a UseTask returned null instead of a task."); }
        catch (Exception error) { return Task.FromException<T>(error); }
    }

    private async void ContinueAfter(Load load)
    {
        try { await load.Task; }
        catch (Exception error)
        {
            // Rendering again throws it where a boundary can catch it. After a cancellation, nothing on the page has to do with it.
            if (load.Cancellation.IsCancellationRequested && error is not OperationCanceledException) Component.ReportUnhandled(error);
        }
        if (_loads.Contains(load)) Component.ContinueAfterLoading(load.Task);
    }

    /// <summary>The page shows a render with this load, so what the same component loaded for it before isn't needed anymore.</summary>
    private void Keep(Load load, TransitionLane? lane)
    {
        // Before the page changed, the component may have rendered several times, and only the last one counts.
        if (load != (lane is null ? _readUrgently : _readInLane)) return;
        load.Lane = null;
        Drop(other => other != load && (other.Lane is null || other.Lane.Actual == lane));
    }

    private void Drop(Predicate<Load> isUseless)
    {
        foreach (var load in _loads.FindAll(isUseless))
        {
            _loads.Remove(load);
            if (load.Task.IsCompleted) continue;
            try { load.Cancellation.Cancel(); }
            catch (AggregateException error) { Component.ReportUnhandled(error); }
        }
    }
}

public static partial class State
{
    /// <summary>
    /// Loads data for the component, and returns it once it's there. Until then, the nearest Suspense above the component
    /// shows its fallback, or, in a transition, the page stays as it was. Exceptions go to the nearest ErrorBoundary.
    /// </summary>
    /// <param name="load">Runs when the component first renders, and when the deps change. That cancels the token of the last run.</param>
    /// <param name="deps">What the data depends on. Add a counter to load again on purpose.</param>
    public static T UseTask<T>(Func<CancellationToken, Task<T>> load, Deps deps)
    {
        if (deps.IsNone) throw new ArgumentException("UseTask needs deps, or it would load again on every render. For data that depends on nothing, use Deps.Once.", nameof(deps));
        var cell = Dispatcher.Required.UseCell(component =>
        {
            var kept = component.Keep(() => new TaskCell<T> { Component = component });
            kept.Component = component;
            return kept;
        });
        return cell.Read(load, deps);
    }

    /// <summary>For a function that can't be cancelled.</summary>
    /// <inheritdoc cref="UseTask{T}(Func{CancellationToken, Task{T}}, Deps)"/>
    public static T UseTask<T>(Func<Task<T>> load, Deps deps) => UseTask(_ => load(), deps);
}
