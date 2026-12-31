namespace Fibra;

/// <summary>What one component did in an update of the page.</summary>
internal readonly record struct RecordedRender(Fiber Fiber, ShownRender Render);

/// <summary>An update of the page, and the components that rendered for it, from top to bottom.</summary>
/// <param name="Root">The root's number in the browser.</param>
/// <param name="Trigger">What asked for it, such as "Click in &lt;OrderRow&gt;".</param>
internal sealed record RecordedUpdate(int Number, int Root, string Trigger, IReadOnlyList<RecordedRender> Renders)
{
    /// <summary>How long the code of the components took.</summary>
    public TimeSpan Time { get; } = new(Renders.Sum(render => render.Render.Now.Time.Ticks));
}

/// <summary>The updates since someone pressed Record. It forgets the oldest ones, because each render keeps its props and state.</summary>
internal sealed class Recording(int maxUpdates = 1_000, int maxRenders = 20_000)
{
    private readonly Queue<RecordedUpdate> _updates = [];
    private int _last, _renders;

    /// <summary>The number of the oldest one that it still has.</summary>
    public int First => _last - _updates.Count + 1;

    public void Add(int root, string trigger, IReadOnlyList<RecordedRender> renders)
    {
        _updates.Enqueue(new(++_last, root, trigger, renders));
        _renders += renders.Count;
        // The new one always stays, however large it is.
        while (_updates.Count > 1 && (_updates.Count > maxUpdates || _renders > maxRenders)) _renders -= _updates.Dequeue().Renders.Count;
    }

    public IEnumerable<RecordedUpdate> After(int number) => _updates.Skip(number - First + 1);
    public RecordedUpdate? Find(int number) => _updates.FirstOrDefault(update => update.Number == number);
}
