namespace Fibra;

public static partial class State
{
    /// <summary>
    /// Returns data that components share, once it's there. Until then, the nearest Suspense above the component shows its
    /// fallback, or, in a transition, the page stays as it was. Exceptions go to the nearest ErrorBoundary. When the data
    /// changes later, the component renders again.
    /// </summary>
    public static T UseTask<TKey, T>(Query<TKey, T> query, TKey key) where TKey : notnull
    {
        var entry = query.EntryOf(key, QueryCache.Current);
        UseTask(async cancel => { await entry.WaitAsync(cancel); return true; }, [entry]);
        return UseLatest(entry.Use, () => (entry.Value, entry.IsForgotten), entry);
    }

    /// <summary>For data that depends on nothing.</summary>
    /// <inheritdoc cref="UseTask{TKey, T}(Query{TKey, T}, TKey)"/>
    public static T UseTask<T>(Query<T> query) => UseTask(query.Inner, default);

    /// <summary>
    /// Loads data from several queries, or together with other data. When the data of a query that it has read changes
    /// later, the function runs again, and the page keeps the old result until the new one is there.
    /// </summary>
    /// <param name="load">Reads the queries with <see cref="QueryReader.Get{TKey, T}(Query{TKey, T}, TKey)"/>. To load at once, start everything before the first await.</param>
    /// <param name="deps">What the function depends on besides the queries, such as their keys.</param>
    /// <inheritdoc cref="UseTask{TKey, T}(Query{TKey, T}, TKey)"/>
    public static T UseTask<T>(Func<QueryReader, CancellationToken, Task<T>> load, Deps deps)
    {
        // Once all data was cleared, it must load again.
        Deps all = deps.IsNone ? deps : [.. deps, QueryCache.Current.Generation];
        var data = UseTask(cancel => JoinedData<T>.LoadAsync(load, cancel), all);
        return UseLatest(data.Use, () => (data.Value, data.IsForgotten), data);
    }

    /// <summary>Renders again when there's a newer value.</summary>
    /// <param name="use">Says that a component is on the page with the data.</param>
    /// <param name="read">The value, and whether the component has to get its data anew.</param>
    /// <param name="source">What the functions belong to.</param>
    private static T UseLatest<T>(Func<IComponentInstance, Action, Action> use, Func<(T Value, bool IsForgotten)> read, object source)
    {
        var component = Dispatcher.Required.UseCell(component => new QueryUser(component)).Component;
        var subscribe = UseMemo<Func<Action, Action>>(() => onChange => use(component, onChange), [source]);
        return UseStore(subscribe, read, nameof(UseTask), latest => latest.Value).Value;
    }

    private sealed record QueryUser(IComponentInstance Component) : IQueryHook;
}
