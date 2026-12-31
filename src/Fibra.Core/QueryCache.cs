namespace Fibra;

/// <summary>What the queries of one running app have loaded. Each page of a test has its own, so that tests don't see each other's data.</summary>
internal sealed class QueryCache(TimeProvider time)
{
    private static readonly QueryCache Default = new(TimeProvider.System);

    private static readonly TimeSpan CleanupInterval = TimeSpan.FromSeconds(10);

    private readonly Dictionary<(object Query, object Key), IQueryEntry> _entries = [];
    private TimeSpan _cleanedUpAt;

    /// <summary>Finds the cache of the page whose code runs. Fibra.Testing sets it. There's only one in a browser.</summary>
    public static Func<QueryCache?> Finder { get; set; } = () => null;

    public static QueryCache Current => Finder() ?? Default;

    /// <summary>For each query that a test has replaced, the function that loads instead. Clear keeps them.</summary>
    public Dictionary<object, Delegate> Stubs { get; } = [];

    /// <summary>For each query, the function that a test has save instead.</summary>
    public Dictionary<object, Func<Task>> SaveStubs { get; } = [];

    /// <summary>How many keys it has data for, or loads it.</summary>
    public int Count => _entries.Count;

    /// <summary>How often all data was cleared.</summary>
    public int Generation { get; private set; }

    /// <summary>The time since some fixed moment.</summary>
    public TimeSpan Now => time.GetElapsedTime(0);

    public IQueryEntry? Find(object query, object key) => _entries.GetValueOrDefault((query, key));

    public IEnumerable<IQueryEntry> AllOf(object query) => [.. _entries.Where(e => e.Key.Query == query).Select(e => e.Value)];

    public IQueryEntry GetOrAdd(object query, object key, Func<IQueryEntry> create)
    {
        if (_entries.TryGetValue((query, key), out var known) && !known.IsExpired(Now)) return known;
        known?.Forget();
        RemoveExpired();
        return _entries[(query, key)] = create();
    }

    /// <summary>Also goes on when the app's code throws for one of them, which it can do when its load is cancelled.</summary>
    public static void ForEach(IEnumerable<IQueryEntry> entries, Action<IQueryEntry> action)
    {
        List<Exception> errors = [];
        foreach (var entry in entries)
        {
            try { action(entry); }
            catch (Exception error) { errors.Add(error); }
        }
        if (errors.Count > 0) throw new AggregateException(errors).Flatten();
    }

    public void Clear()
    {
        IQueryEntry[] all = [.. _entries.Values];
        _entries.Clear();
        Generation++;
        ForEach(all, entry => entry.Forget());
    }

    /// <summary>Not with a timer, because old data does no harm until there's more of it. Not each time, because there can be many keys.</summary>
    private void RemoveExpired()
    {
        var now = Now;
        if (now - _cleanedUpAt < CleanupInterval) return;
        _cleanedUpAt = now;
        foreach (var (id, entry) in _entries)
        {
            if (!entry.IsExpired(now)) continue;
            _entries.Remove(id);
            // A transition may still have it.
            entry.Forget();
        }
    }
}

internal interface IQueryEntry
{
    bool IsExpired(TimeSpan now);
    void Invalidate();

    /// <summary>For an entry that the cache doesn't have anymore. Components that have it get another one.</summary>
    void Forget();
}
