namespace Fibra;

/// <summary>Loaded data, with the changes on top that the page shows before the server's data has them.</summary>
internal sealed class QueryChanges<T>
{
    private readonly List<QueryChange<T>> _changes = [];
    private T _loaded = default!;

    /// <summary>The data with all changes.</summary>
    public T Value { get; private set; } = default!;

    /// <summary>While this is true, nobody knows whether a load would have the changes already.</summary>
    public bool IsSaving => _changes.Any(change => !change.IsSaved);

    /// <summary>Whether there are changes since the last load began, so that its answer may have them or not.</summary>
    public bool HasNew => _changes.Any(change => !change.IsInLoad);

    /// <summary>Call it when nothing is being saved. The answer then has all changes.</summary>
    public void BeginLoad() => _changes.ForEach(change => change.IsInLoad = true);

    /// <summary>For an answer that has all changes.</summary>
    public void Set(T loaded)
    {
        _changes.Clear();
        Value = _loaded = loaded;
    }

    public QueryChange<T> Add(Func<T, T> apply)
    {
        Value = apply(Value);
        var change = new QueryChange<T>(apply);
        _changes.Add(change);
        return change;
    }

    /// <summary>Returns false when the change was gone already.</summary>
    /// <param name="onError">For later changes that don't work without this one. They go too.</param>
    public bool Remove(QueryChange<T> change, Action<Exception> onError)
    {
        if (!_changes.Remove(change)) return false;
        Value = _loaded;
        foreach (var later in _changes.ToArray())
        {
            try { Value = later.Apply(Value); }
            catch (Exception error)
            {
                _changes.Remove(later);
                onError(error);
            }
        }
        return true;
    }

    /// <summary>For data that nothing shows anymore.</summary>
    public void Clear() => _changes.Clear();
}

internal sealed class QueryChange<T>(Func<T, T> apply)
{
    public Func<T, T> Apply { get; } = apply;
    public bool IsSaved { get; set; }

    /// <summary>Whether the last load began after it was saved.</summary>
    public bool IsInLoad { get; set; }
}
