namespace Fibra;

/// <summary>Starts a transition: the state that the action sets may take its time to reach the page.</summary>
public delegate void TransitionStarter(Action action);

/// <summary>Knows whether the transitions that a component started are done.</summary>
internal sealed class TransitionCell : IInspectable
{
    private readonly StateCell<bool> _isPending;
    private readonly IComponentInstance _component;
    private int _running;

    public TransitionCell(IComponentInstance component)
    {
        _component = component;
        _isPending = new(false, component);
        Starter = Start;
    }

    public bool IsPending => _isPending.Value;
    public TransitionStarter Starter { get; }

    public string Hook => nameof(State.UseTransition);
    public object? Shown => IsPending;

    private void Start(Action action)
    {
        Show();
        TransitionScope.Run(true, () =>
        {
            try { action(); }
            finally { Hide(); }
        }, source: this);
    }

    public async void StartAsync(Func<Task> action)
    {
        _running++;
        Show();
        await TransitionScope.RunAsync(async () =>
        {
            try { await action(); }
            catch (Exception error) { _component.ReportError(error); }
            _running--;
            Hide();
        }, source: this);
    }

    // At once, also inside another transition.
    private void Show() => TransitionScope.Run(false, () => _isPending.Set(true));

    /// <summary>Inside the transition, so it reaches the page together with the rest.</summary>
    private void Hide()
    {
        if (_running == 0) _isPending.Set(false);
    }
}

/// <summary>Holds on to a value until a transition has rendered with the next one.</summary>
internal sealed class DeferredCell<T>(T initial, IComponentInstance component) : IInspectable
{
    /// <summary>Next is the value that a transition of its own is going to show, if HasNext.</summary>
    private readonly Journaled<(T Value, bool HasRendered, bool HasNext, T Next)> _state = new((initial, false, false, initial));

    public T Next(T value)
    {
        var (last, hasRendered, hasNext, next) = _state.State;
        if (!hasRendered) _state.Edit().HasRendered = true;
        if (AreEqual(last, value))
        {
            if (hasNext) _state.Edit().HasNext = false;
            return last;
        }
        if (Journal.Current is { } journal)
        {
            // Another transition doesn't have to wait for the value.
            if (hasNext && AreEqual(next, value) && !journal.Lane.IsFrom(this)) return last;
            if (hasRendered)
            {
                _state.Edit() = (value, true, false, value);
                return value;
            }
            // On the first render, the value to start with also counts in a transition.
        }
        else _state.Edit() = (last, true, true, value);
        TransitionScope.Run(true, () => component.RequestTransition(component.BeginUpdate()!, null), source: this);
        return last;
    }

    public string Hook => nameof(State.UseDeferredValue);
    public object? Shown => _state.State.Value;

    private static bool AreEqual(T a, T b) => EqualityComparer<T>.Default.Equals(a, b);
}

public static partial class State
{
    /// <summary>
    /// For updates that take long to render, such as a new filter for a long list. The page stays usable while they
    /// render, and starts over when something else changes. Returns whether a transition is still going on, and the function that starts one.
    /// </summary>
    public static (bool isPending, TransitionStarter startTransition) UseTransition()
    {
        var cell = Dispatcher.Required.UseCell(component => new TransitionCell(component));
        return (cell.IsPending, cell.Starter);
    }

    /// <summary>Like the function from UseTransition, for code outside of components.</summary>
    public static void StartTransition(Action action) => TransitionScope.Run(true, action);

    /// <summary>
    /// Returns the previous value first, and renders again with the new one in a transition. Give it to a slow part of
    /// the page, so that the rest doesn't wait for that part.
    /// </summary>
    public static T UseDeferredValue<T>(T value) => UseDeferredValue(value, value);

    /// <summary>The same, with a value for the first render.</summary>
    /// <param name="value">The latest value.</param>
    /// <param name="initial">For the first render, when there's no previous value.</param>
    public static T UseDeferredValue<T>(T value, T initial) =>
        Dispatcher.Required.UseCell(component => new DeferredCell<T>(initial, component)).Next(value);
}

/// <summary>What the function from UseTransition can do besides being called.</summary>
public static class TransitionExtensions
{
    /// <summary>A transition that waits for something. It's pending until the task is done. Exceptions go to the nearest ErrorBoundary.</summary>
    public static void Async(this TransitionStarter starter, Func<Task> action)
    {
        if (starter.Target is not TransitionCell cell)
            throw new InvalidOperationException("Async only works on the function returned by UseTransition.");
        cell.StartAsync(action);
    }
}
