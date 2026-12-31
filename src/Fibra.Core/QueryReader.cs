namespace Fibra;

/// <summary>Reads queries inside a <c>UseTask</c>, which then follows their data.</summary>
public sealed class QueryReader
{
    private readonly QueryCache _cache;
    private readonly CancellationToken _cancel;
    private readonly List<IQueryRead> _reads = [];

    internal QueryReader(QueryCache cache, CancellationToken cancel) => (_cache, _cancel) = (cache, cancel);

    internal IReadOnlyList<IQueryRead> Reads => _reads;

    /// <summary>
    /// Starts to load the data, unless it's there or loads already. To load several at once, call this for all of them
    /// before the first await.
    /// </summary>
    public async Task<T> Get<TKey, T>(Query<TKey, T> query, TKey key) where TKey : notnull
    {
        var entry = query.EntryOf(key, _cache);
        await entry.WaitAsync(_cancel);
        if (entry.IsForgotten) throw new OperationCanceledException("All data was cleared.");
        var value = entry.Value;
        _reads.Add(new QueryRead<T>(entry, value));
        return value;
    }

    /// <summary>For data that depends on nothing.</summary>
    /// <inheritdoc cref="Get{TKey, T}(Query{TKey, T}, TKey)"/>
    public Task<T> Get<T>(Query<T> query) => Get(query.Inner, default);
}

/// <summary>What a function has read from a query.</summary>
internal interface IQueryRead
{
    /// <summary>Whether the query has other data now.</summary>
    bool IsOutdated { get; }

    /// <inheritdoc cref="QueryEntry{T}.Use"/>
    Action Use(IComponentInstance component, Action onChange);
}

internal sealed class QueryRead<T>(QueryEntry<T> entry, T value) : IQueryRead
{
    public bool IsOutdated => entry.IsForgotten || !EqualityComparer<T>.Default.Equals(entry.Value, value);
    public Action Use(IComponentInstance component, Action onChange) => entry.Use(component, onChange);
}
