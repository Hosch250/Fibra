namespace Fibra;

/// <summary>What concerns the data of all queries.</summary>
public static class Query
{
    /// <summary>
    /// Forgets all data, such as after logging out. Components that still show some load it again, and don't keep the old
    /// data meanwhile.
    /// </summary>
    public static void Clear() => QueryCache.Current.Clear();
}

/// <summary>
/// Data that components share: those that use the same key get it from one request. Keep it in a static field, and read
/// it with <c>UseTask(query, key)</c>.
/// </summary>
/// <param name="load">Loads the data for a key. The token is cancelled when no component waits for it anymore.</param>
/// <typeparam name="TKey">What the data depends on. For several values, use a record or a tuple. Keys are compared with Equals.</typeparam>
/// <typeparam name="T">The data.</typeparam>
public sealed class Query<TKey, T>(Func<TKey, CancellationToken, Task<T>> load) where TKey : notnull
{
    /// <summary>For a function that can't be cancelled.</summary>
    /// <inheritdoc cref="Query{TKey, T}(Func{TKey, CancellationToken, Task{T}})"/>
    public Query(Func<TKey, Task<T>> load) : this((key, _) => load(key)) { }

    /// <summary>How long data is kept that no component shows. Five minutes by default, and at least ten seconds.</summary>
    public TimeSpan KeepFor { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>Loads data that a component will probably need soon. Does nothing when it's there already.</summary>
    public void Preload(TKey key) => EntryOf(key, QueryCache.Current).Preload();

    /// <summary>
    /// Says that the data for a key has changed, such as after saving. Components that show it load it again, and keep
    /// the old data until the new is there. Other data loads again when a component needs it.
    /// </summary>
    public void Invalidate(TKey key) => QueryCache.Current.Find(this, key)?.Invalidate();

    /// <summary>Says that the data for all keys has changed.</summary>
    /// <inheritdoc cref="Invalidate(TKey)"/>
    public void Invalidate() => QueryCache.ForEach(QueryCache.Current.AllOf(this), entry => entry.Invalidate());

    internal QueryEntry<T> EntryOf(TKey key, QueryCache cache) =>
        (QueryEntry<T>)cache.GetOrAdd(this, key, () => new QueryEntry<T>(cache, cancel => LoadOf(cache)(key, cancel), KeepFor));

    /// <summary>Looks each time, because a test can replace it after the first load.</summary>
    private Func<TKey, CancellationToken, Task<T>> LoadOf(QueryCache cache) =>
        cache.Stubs.TryGetValue(this, out var stub) ? (Func<TKey, CancellationToken, Task<T>>)stub : load;
}

/// <summary>Data that components share and that depends on nothing, such as the current user. Read it with <c>UseTask(query)</c>.</summary>
/// <param name="load">Loads the data. The token is cancelled when no component waits for it anymore.</param>
public sealed class Query<T>(Func<CancellationToken, Task<T>> load)
{
    private readonly Func<CancellationToken, Task<T>> _load = load;
    private Query<ValueTuple, T>? _inner;

    /// <summary>For a function that can't be cancelled.</summary>
    /// <inheritdoc cref="Query{T}(Func{CancellationToken, Task{T}})"/>
    public Query(Func<Task<T>> load) : this(_ => load()) { }

    /// <inheritdoc cref="Query{TKey, T}.KeepFor"/>
    public TimeSpan KeepFor { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>The same with a key that has only one value. Tests that run at the same time must get the same one.</summary>
    internal Query<ValueTuple, T> Inner =>
        LazyInitializer.EnsureInitialized(ref _inner, () => new((_, cancel) => _load(cancel)) { KeepFor = KeepFor });

    /// <inheritdoc cref="Query{TKey, T}.Preload"/>
    public void Preload() => Inner.Preload(default);

    /// <summary>
    /// Says that the data has changed, such as after saving. Components that show it load it again, and keep the old data
    /// until the new is there.
    /// </summary>
    public void Invalidate() => Inner.Invalidate();
}
