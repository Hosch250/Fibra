namespace Fibra;

/// <summary>What UseSyncExternalStore keeps.</summary>
/// <param name="hook">The hook that the component called.</param>
/// <param name="show">What DevTools shows of a value.</param>
internal sealed class StoreCell<T>(IComponentInstance component, string hook, Func<T, object?> show) : IInspectable
{
    private readonly Journaled<(T Value, bool _)> _rendered = new(default);

    /// <summary>Only set to render the component again.</summary>
    public StateCell<int> Version { get; } = new(0, component);
    /// <summary>What the page shows, and how to read the store.</summary>
    public (Func<T> Read, T Value) Latest { get; set; }
    public T Rendered { set => _rendered.Edit().Value = value; }

    public string Hook => hook;
    public object? Shown => show(_rendered.State.Value);
}

public static partial class State
{
    /// <summary>Reads a value that lives outside Fibra, and re-renders when it changes.</summary>
    /// <param name="subscribe">Gets a callback to call on each change, and returns the action that unsubscribes.</param>
    public static T UseSyncExternalStore<T>(Func<Action, Action> subscribe, Func<T> getSnapshot) =>
        UseStore(subscribe, getSnapshot, nameof(UseSyncExternalStore), value => value);

    /// <inheritdoc cref="StoreCell{T}"/>
    private static T UseStore<T>(Func<Action, Action> subscribe, Func<T> getSnapshot, string hook, Func<T, object?> show)
    {
        var cell = Dispatcher.Required.UseCell(component => new StoreCell<T>(component, hook, show));
        var value = getSnapshot();
        cell.Rendered = value;
        UseLayoutEffect(() => { cell.Latest = (getSnapshot, value); }, Deps.None);
        UseEffect(() =>
        {
            void Check()
            {
                var (read, last) = cell.Latest;
                if (EqualityComparer<T>.Default.Equals(read(), last)) return;
                // At once, also from a transition: components that read the store must not show different values of it.
                TransitionScope.Run(false, () => cell.Version.Update(v => v + 1));
            }
            Check(); // It may have changed since the render.
            return subscribe(Check);
        }, [subscribe]);
        return value;
    }
}
