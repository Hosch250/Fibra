namespace Fibra;

/// <summary>What the hooks need from the renderer. It installs one while it renders.</summary>
public interface IDispatcher
{
    /// <summary>The object that the next hook of this component keeps between renders. Created on the first render.</summary>
    T UseCell<T>(Func<IComponentInstance, T> create) where T : class;

    /// <summary>The nearest value provided for a context, or the default. The component re-renders when it changes.</summary>
    T ReadContext<T>(Type context, Func<T> defaultValue);

    /// <summary>An id that no other call returns.</summary>
    string NewId();
}

/// <summary>A component in the tree, as its hooks see it.</summary>
public interface IComponentInstance
{
    /// <summary>
    /// Must come before each change of state. Returns the transition that the change belongs to, which can be because of the
    /// code that makes it, or because that transition renders right now. Null when the change is urgent, or the component is gone.
    /// </summary>
    TransitionLane? BeginUpdate();

    /// <summary>Asks for a render, because a change of state is urgent.</summary>
    void RequestUpdate();

    /// <summary>Asks for a render in a transition.</summary>
    /// <param name="finish">Called when that transition is on the page.</param>
    void RequestTransition(TransitionLane lane, Action? finish);

    /// <summary>Sends an exception to the nearest ErrorBoundary.</summary>
    void ReportError(Exception error);

    /// <summary>Reports an exception without changing the page.</summary>
    void ReportUnhandled(Exception error);

    /// <summary>Runs an action once the current render is on the page. Never, when the render is thrown away.</summary>
    void AfterCommit(Action action);

    /// <summary>
    /// For a hook that creates its object: returns the one that it created when a transition tried to render the same new
    /// component before, and had to wait.
    /// </summary>
    internal T Keep<T>(Func<T> create) where T : LoadingCell;

    /// <summary>Renders again what waited for the component's data.</summary>
    void ContinueAfterLoading(Task data);
}

/// <summary>Connects the hooks with the renderer. Apps don't need it.</summary>
public static class Dispatcher
{
    // Per thread, so tests that render in parallel don't see each other's renderer.
    [ThreadStatic] private static IDispatcher? _current;

    /// <summary>The renderer whose component renders right now on this thread, or null.</summary>
    public static IDispatcher? Current { get => _current; set => _current = value; }

    internal static IDispatcher Required =>
        _current ?? throw new InvalidOperationException("Hooks can only be called while a component renders.");
}
