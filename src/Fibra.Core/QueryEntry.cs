namespace Fibra;

/// <summary>The data of a query for one key.</summary>
/// <param name="id">Its key in the cache.</param>
/// <param name="keepFor">How long to keep the data when no component shows it.</param>
internal sealed class QueryEntry<T>(QueryCache cache, (object Query, object Key) id, Func<CancellationToken, Task<T>> load, TimeSpan keepFor) : IQueryEntry
{
    /// <summary>
    /// Data as new as this isn't loaded again when it comes back to the page: it may have been preloaded, or moved. It's
    /// always kept that long, or it could be gone before the components that waited for it read it.
    /// </summary>
    private static readonly TimeSpan NewFor = TimeSpan.FromSeconds(10);

    private readonly List<(IComponentInstance Component, Action OnChange)> _users = [];
    /// <summary>Done once there's data, or an error instead.</summary>
    private TaskCompletionSource<T> _first = new();
    private CancellationTokenSource? _loading;
    private int _waiting;
    private bool _isPreloading;
    /// <summary>Whether the data has changed on the server, as far as the app knows.</summary>
    private bool _isStale;
    private TimeSpan _loadedAt, _unusedSince = cache.Now;

    /// <summary>The latest data. Only when <see cref="WaitAsync"/> is done.</summary>
    public T Value { get; private set; } = default!;

    private bool HasValue => _first.Task.IsCompletedSuccessfully;

    public bool IsExpired(TimeSpan now)
    {
        if (_users.Count > 0 || _loading is not null) return false;
        var unused = now - (_loadedAt > _unusedSince ? _loadedAt : _unusedSince);
        return unused > keepFor && unused > NewFor;
    }

    /// <summary>For a component that needs the data and hasn't asked for it yet. Loads it if it isn't there.</summary>
    /// <param name="cancel">Cancelled when the component doesn't wait anymore.</param>
    public Task<T> WaitAsync(CancellationToken cancel)
    {
        LoadIfNeeded();
        var first = _first;
        if (first.Task.IsCompleted) return first.Task;
        _waiting++;
        cancel.Register(() => StopWaiting(first));
        return first.Task.WaitAsync(cancel);
    }

    public void Preload()
    {
        LoadIfNeeded();
        _isPreloading = !_first.Task.IsCompleted;
    }

    public void Invalidate()
    {
        _isStale = true;
        // What loads now may have been read before the change.
        if (_users.Count > 0 || _loading is not null) Load();
    }

    /// <summary>For a component that is on the page with the data. Returns the action that ends it.</summary>
    /// <param name="onChange">Called when there's newer data.</param>
    public Action Use(IComponentInstance component, Action onChange)
    {
        cache.Restore(id, this);
        var user = (component, onChange);
        _users.Add(user);
        if (_users.Count == 1 && _loading is null && (_isStale || cache.Now - _loadedAt > NewFor)) Load();
        return () =>
        {
            _users.Remove(user);
            if (_users.Count == 0) _unusedSince = cache.Now;
        };
    }

    private void LoadIfNeeded()
    {
        // After an error, and when nothing shows the old data, it starts over.
        if (_first.Task.IsFaulted || (HasValue && _isStale && _users.Count == 0)) _first = new();
        if (!_first.Task.IsCompleted && _loading is null) Load();
    }

    private void StopWaiting(TaskCompletionSource<T> first)
    {
        if (first != _first || first.Task.IsCompleted || --_waiting > 0 || _isPreloading) return;
        _unusedSince = cache.Now;
        Cancel();
    }

    private void Cancel()
    {
        var loading = _loading;
        _loading = null;
        loading?.Cancel();
    }

    private void Load()
    {
        Cancel();
        _loading = new();
        // Not "async void", which xUnit would wait for.
        _ = LoadAsync(_loading);
    }

    private async Task LoadAsync(CancellationTokenSource loading)
    {
        T value;
        try { value = await (load(loading.Token) ?? throw new InvalidOperationException("The function of a Query returned null instead of a task.")); }
        catch (Exception error)
        {
            if (loading == _loading) Fail(error);
            return;
        }
        // Another load has taken its place, or nothing needs it anymore.
        if (loading != _loading) return;
        (Value, _loadedAt, _isStale) = (value, cache.Now, false);
        End();
        _first.TrySetResult(value);
        foreach (var user in _users.ToArray()) user.OnChange();
    }

    /// <summary>Old data stays on the page, because it's more useful than an error. Without any, the components that wait throw it.</summary>
    private void Fail(Exception error)
    {
        End();
        _isStale = true;
        if (!HasValue)
        {
            _first.TrySetException(error);
            // It may have been a preload, which nothing waits for.
            _ = _first.Task.Exception;
        }
        else if (_users.Count > 0) _users[0].Component.ReportUnhandled(error);
    }

    private void End() => (_loading, _waiting, _isPreloading) = (null, 0, false);
}
