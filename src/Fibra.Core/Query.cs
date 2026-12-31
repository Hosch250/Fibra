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

    /// <summary>
    /// Shows a change at once in all components that show the data for a key, and saves it. Then the data loads again. If
    /// the save fails, the change goes away, and the exception comes from here.
    /// </summary>
    /// <param name="key">The key of the data to change.</param>
    /// <param name="change">Returns the changed data, and leaves the old as it is. Isn't called when there's no data yet.</param>
    /// <param name="save">Changes the data on the server, and throws if that fails. The task here ends with it.</param>
    public async Task UpdateAsync(TKey key, Func<T, T> change, Func<Task> save)
    {
        var cache = QueryCache.Current;
        var entry = (QueryEntry<T>?)cache.Find(this, key);
        var shown = entry?.Change(change);
        var stub = cache.SaveStubs.GetValueOrDefault(this);
        try { await ((stub ?? save)() ?? throw new InvalidOperationException("The save function of UpdateAsync returned null instead of a task.")); }
        catch when (shown is not null)
        {
            entry!.TakeBack(shown);
            throw;
        }
        shown?.IsSaved = true;
        if (stub is not null) KeepInStub(cache, key, change);
        // The data may have been cleared meanwhile, and be another entry now.
        cache.Find(this, key)?.Invalidate();
    }

    internal QueryEntry<T> EntryOf(TKey key, QueryCache cache) =>
        (QueryEntry<T>)cache.GetOrAdd(this, key, () => new QueryEntry<T>(cache, cancel => LoadOf(cache)(key, cancel), KeepFor));

    /// <summary>Without a server, later loads in a test wouldn't have what was saved.</summary>
    private void KeepInStub(QueryCache cache, TKey key, Func<T, T> change)
    {
        var before = LoadOf(cache);
        cache.Stubs[this] = async Task<T> (TKey asked, CancellationToken cancel) =>
        {
            var data = await before(asked, cancel);
            return EqualityComparer<TKey>.Default.Equals(asked, key) ? change(data) : data;
        };
    }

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

    /// <summary>
    /// Shows a change at once in all components that show the data, and saves it. Then the data loads again. If the save
    /// fails, the change goes away, and the exception comes from here.
    /// </summary>
    /// <inheritdoc cref="Query{TKey, T}.UpdateAsync"/>
    public Task UpdateAsync(Func<T, T> change, Func<Task> save) => Inner.UpdateAsync(default, change, save);
}
