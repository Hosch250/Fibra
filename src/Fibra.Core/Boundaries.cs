namespace Fibra;

/// <summary>Shows a fallback instead of its children after one of them threw (spec 5.6).</summary>
public sealed class ErrorBoundary : Element
{
    private ErrorBoundary(object? key) : base(key) { }

    /// <summary>Gets the exception, and an action that renders the children again.</summary>
    public required Func<Exception, Action, Node?> Fallback { get; init; }
    /// <summary>Runs once per caught exception, for logging.</summary>
    public required Action<Exception>? OnError { get; init; }
    /// <summary>What to show as long as nothing throws.</summary>
    public required Children Children { get; init; }

    /// <summary>What &lt;ErrorBoundary&gt; lowers to.</summary>
    /// <param name="fallback">Gets the exception, and an action that renders the children again.</param>
    /// <param name="onError">Runs once per caught exception, for logging.</param>
    public static Element Create(
        Func<Exception, Action, Node?> fallback, Action<Exception>? onError = null, Children children = default, object? key = null) =>
        new ErrorBoundary(key) { Fallback = fallback, OnError = onError, Children = children };
}

/// <summary>Shows a fallback while something below it loads: the data of a UseTask, or the code of a [Lazy] component (spec 5.11).</summary>
public sealed class Suspense : Element
{
    private Suspense(object? key) : base(key) { }

    /// <summary>What to show while something loads. Null shows nothing.</summary>
    public required Node? Fallback { get; init; }
    /// <summary>What to show once it's there.</summary>
    public required Children Children { get; init; }

    /// <summary>What &lt;Suspense&gt; lowers to.</summary>
    public static Element Create(Node? fallback = null, Children children = default, object? key = null) =>
        new Suspense(key) { Fallback = fallback, Children = children };
}
