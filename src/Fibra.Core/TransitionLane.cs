using System.ComponentModel;

namespace Fibra;

/// <summary>
/// Transitions that render and reach the page together, apart from those in other lanes. Each transition starts with a
/// lane of its own. Two lanes join when they change the same state, so that a state never has more than one pending value.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class TransitionLane
{
    private static int _last;
    private readonly int _number = Interlocked.Increment(ref _last);
    private readonly HashSet<object> _sources;
    private TransitionLane? _joined;

    internal TransitionLane(object source) => _sources = [source];

    /// <summary>The lane that this one became a part of, or the lane itself.</summary>
    internal TransitionLane Actual => _joined?.Actual ?? this;

    /// <summary>The components to render in the next transition.</summary>
    internal HashSet<IComponentInstance> Components { get; } = [];
    /// <summary>What to do when the lane is on the page.</summary>
    internal HashSet<Action> Finish { get; } = [];
    /// <summary>The code that the lane waits for.</summary>
    internal Dictionary<LazyAssembly, Task> Loads { get; } = [];
    /// <summary>What its new components load, by their place in the tree and the position of the hook.</summary>
    internal Dictionary<(object Place, int Hook), LoadingCell> Kept { get; } = [];
    /// <summary>The code and data that its last render found missing.</summary>
    internal HashSet<Task> Missing { get; } = [];
    /// <summary>What its last render depended on, if it had to wait. When the page changes there, it may not have to anymore.</summary>
    internal HashSet<object> Seen { get; } = [];
    /// <summary>Whether it can't go on before something missing has loaded, or something that it has seen has changed.</summary>
    internal bool IsBlocked { get; set; }
    /// <summary>When it began to render.</summary>
    internal TimeSpan? Start { get; set; }
    /// <summary>Whether another lane joined since the last render started, which then has to start over.</summary>
    internal bool HasGrown { get; set; }

    /// <param name="source">What starts the transitions, such as a UseTransition. All that it starts belongs together.</param>
    internal bool IsFrom(object source) => _sources.Contains(source);

    /// <summary>Whether its last render depended on one of these. Goes through the smaller set.</summary>
    internal bool HasSeen(HashSet<object> changed) => changed.Count < Seen.Count ? Seen.Overlaps(changed) : changed.Overlaps(Seen);

    /// <summary>Makes one lane out of two, and returns it: the older one, so that it keeps its turn.</summary>
    internal TransitionLane Join(TransitionLane other)
    {
        var (first, second) = (Actual, other.Actual);
        if (first == second) return first;
        if (second._number < first._number) (first, second) = (second, first);
        first._sources.UnionWith(second._sources);
        first.Components.UnionWith(second.Components);
        first.Finish.UnionWith(second.Finish);
        foreach (var (assembly, load) in second.Loads) first.Loads.TryAdd(assembly, load);
        foreach (var (place, cell) in second.Kept) first.Kept.TryAdd(place, cell);
        first.Start ??= second.Start;
        first.IsBlocked = false;
        first.HasGrown = true;
        second._joined = first;
        return first;
    }
}
