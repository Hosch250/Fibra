namespace Fibra;

/// <summary>Remembers what asked for each update of the page until it's there, in words for the panel.</summary>
internal sealed class UpdateTriggers
{
    /// <summary>For one that was asked for before the recording started.</summary>
    public const string Unknown = "Update";

    /// <summary>The lane is null for what isn't in a transition.</summary>
    private readonly HashSet<(TransitionLane? Lane, string Text)> _requests = [];
    private string? _cause;

    /// <summary>Everything asked for until the result is disposed has this cause.</summary>
    public IDisposable During(string cause)
    {
        var scope = new Scope(this, _cause);
        _cause = cause;
        return scope;
    }

    private sealed class Scope(UpdateTriggers owner, string? before) : IDisposable
    {
        public void Dispose() => owner._cause = before;
    }

    /// <param name="type">The browser's name, such as "click".</param>
    public IDisposable DuringEvent(string type, Fiber? target)
    {
        var name = char.ToUpperInvariant(type[0]) + type[1..];
        return During(target is not null && InspectedTree.ComponentOf(target) is { } component ? $"{name} in {Describe(component)}" : name);
    }

    public IDisposable DuringLoad(Fiber fiber) => During($"Data arrived for {Describe(fiber)}");

    public void Add(string text) => _requests.Add((null, text));

    /// <summary>Something asked for this fiber to render again.</summary>
    public void Add(Fiber fiber, TransitionLane? lane, bool isInEffect) => _requests.Add((lane, _cause ?? fiber.Kind switch
    {
        FiberKind.Lazy => "The code of a [Lazy] component arrived",
        FiberKind.ErrorBoundary => "An <ErrorBoundary> was reset",
        FiberKind.Host => "A form was reset",
        _ when isInEffect => $"An effect set state of {Describe(fiber)}",
        _ => $"State of {Describe(fiber)} was set",
    }));

    /// <summary>What asked for the update that is on the page now. Null when that isn't known.</summary>
    public string? Take(TransitionLane? lane)
    {
        var taken = _requests.Where(request => request.Lane?.Actual == lane?.Actual).ToList();
        if (taken.Count == 0) return null;
        _requests.ExceptWith(taken);
        return string.Join(", ", taken.Select(request => request.Text).Distinct()) + (lane is null ? "" : " (transition)");
    }

    private static string Describe(Fiber component)
    {
        var key = InspectedTree.KeyOf(component);
        return $"<{InspectedTree.NameOf(component)}{(key is null ? "" : $" key={key}")}>";
    }
}
