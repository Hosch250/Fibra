namespace Fibra;

/// <summary>
/// Warns when effects set state every time they run. The page still works, so it isn't an error as for layout effects,
/// but it renders all the time.
/// </summary>
internal sealed class EndlessEffectWarning(Root root)
{
    private const int Limit = 50;

    private Fiber? _updated;
    private int _inARow;
    private bool _hasWarned;

    /// <summary>An effect asked for a render.</summary>
    public void Updated(Fiber fiber) => _updated = fiber;

    /// <summary>Call it after the effects have run.</summary>
    public void Check()
    {
        var updated = _updated;
        _updated = null;
        _inARow = updated is null ? 0 : _inARow + 1;
        if (_inARow <= Limit || _hasWarned) return;
        _hasWarned = true;
        root.Warn($"An effect has set the state of <{ComponentNames.Of(updated!.Type!)}> {Limit} times in a row. Does it run after every render? Check its deps.");
    }
}
