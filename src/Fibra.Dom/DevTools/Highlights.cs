namespace Fibra;

/// <summary>The components to flash on the page.</summary>
internal sealed class Highlights
{
    /// <summary>More would only cover the page, and finding their places takes time.</summary>
    private const int Max = 300;

    private readonly Dictionary<Fiber, int> _counts = [];

    public void Add(IEnumerable<RecordedRender> renders)
    {
        foreach (var (fiber, render) in renders)
            if (_counts.TryGetValue(fiber, out var count) || _counts.Count < Max) _counts[fiber] = count + render.Count;
    }

    /// <summary>Those since the last call, and how often each has rendered.</summary>
    public List<(Fiber Fiber, int Count)> Take()
    {
        var taken = _counts.Where(item => !item.Key.IsRemoved).Select(item => (item.Key, item.Value)).ToList();
        _counts.Clear();
        return taken;
    }
}
