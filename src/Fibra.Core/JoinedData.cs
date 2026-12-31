namespace Fibra;

/// <summary>What a function made of the data of queries. While it's on the page, the function runs again when that data changes.</summary>
internal sealed class JoinedData<T>
{
    private readonly Func<QueryReader, CancellationToken, Task<T>> _load;
    private readonly QueryCache _cache = QueryCache.Current;
    private readonly int _generation;
    private IReadOnlyList<IQueryRead> _reads = [];
    /// <summary>End the use of what it has read.</summary>
    private List<Action> _releases = [];
    private CancellationTokenSource? _loading;
    private bool _hasChanged;

    private JoinedData(Func<QueryReader, CancellationToken, Task<T>> load) => (_load, _generation) = (load, _cache.Generation);

    public T Value { get; private set; } = default!;

    /// <summary>Whether all data was cleared since. Then the component needs another one.</summary>
    public bool IsForgotten => _generation != _cache.Generation;

    private bool IsOutdated => _reads.Any(read => read.IsOutdated);

    public static async Task<JoinedData<T>> LoadAsync(Func<QueryReader, CancellationToken, Task<T>> load, CancellationToken cancel)
    {
        var data = new JoinedData<T>(load);
        try { (data.Value, data._reads) = await data.RunAsync(cancel); }
        catch when (data.IsForgotten) { } // The component renders again, and starts over.
        return data;
    }

    /// <summary>For the component that is on the page with it. Returns the action that ends it.</summary>
    /// <param name="onChange">Called when there's a new value.</param>
    public Action Use(IComponentInstance component, Action onChange)
    {
        void Change()
        {
            _hasChanged = true;
            if (IsForgotten) onChange();
            else if (_loading is null && IsOutdated) _ = LoadAgainAsync(component, Change, onChange);
        }
        UseReads(component, Change);
        Change(); // The data may have changed since the function read it.
        return () => End(component);
    }

    private async Task<(T Value, IReadOnlyList<IQueryRead> Reads)> RunAsync(CancellationToken cancel)
    {
        var reader = new QueryReader(_cache, cancel);
        var value = await (_load(reader, cancel) ?? throw new InvalidOperationException("The function in a UseTask returned null instead of a task."));
        return (value, reader.Reads);
    }

    /// <summary>The old value stays until the new one is there, and also when the function fails.</summary>
    private async Task LoadAgainAsync(IComponentInstance component, Action onReadChange, Action onChange)
    {
        var loading = _loading = new();
        do
        {
            _hasChanged = false;
            try
            {
                var (value, reads) = await RunAsync(loading.Token);
                if (loading != _loading || IsForgotten) break;
                (Value, _reads) = (value, reads);
                UseReads(component, onReadChange);
                _hasChanged = IsOutdated;
                onChange();
            }
            catch (Exception error)
            {
                if (loading != _loading || IsForgotten) break;
                component.ReportUnhandled(error);
            }
        }
        while (_hasChanged && loading == _loading);
        if (loading == _loading) _loading = null;
    }

    private void UseReads(IComponentInstance component, Action onChange)
    {
        var old = _releases;
        // First the new ones, because data that nothing uses in between could load again.
        _releases = [.. _reads.Select(read => read.Use(component, onChange))];
        foreach (var release in old) release();
    }

    private void End(IComponentInstance component)
    {
        foreach (var release in _releases) release();
        _releases = [];
        var loading = _loading;
        _loading = null;
        try { loading?.Cancel(); }
        catch (AggregateException error) { component.ReportUnhandled(error); }
    }
}
