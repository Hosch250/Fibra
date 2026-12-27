namespace Fibra;

/// <summary>The user wants to leave a page that UseBlocker holds. Ask them, and call one of the two.</summary>
public sealed class BlockedNavigation
{
    private readonly Action _proceed;
    private readonly Action _stay;

    internal BlockedNavigation(Address to, Action proceed, Action stay) => (To, _proceed, _stay) = (to, proceed, stay);

    /// <summary>Where the user wants to go.</summary>
    public Address To { get; }

    /// <summary>Goes there.</summary>
    public void Proceed() => _proceed();

    /// <summary>Stays, and forgets about it.</summary>
    public void Stay() => _stay();
}

/// <param name="Blocks">Whether going to an address has to wait.</param>
/// <param name="Ask">Gets the address, and what goes there.</param>
internal sealed record Blocker(Func<Address, bool> Blocks, Action<Address, Action> Ask);

/// <summary>The components that want to ask before their page is left.</summary>
internal sealed class Blockers
{
    private readonly List<Blocker> _all = [];
    /// <summary>A move through the history that is being taken back.</summary>
    private (Visit Target, int Steps)? _returning;
    /// <summary>The entry that the user has agreed to go to.</summary>
    private string? _agreed;

    public Action Add(Blocker blocker)
    {
        _all.Add(blocker);
        // For closing the tab, reloading, and links to other sites. The browser shows its own question.
        var stopListening = Window.Listen("beforeunload", (Event e) => e.PreventDefault());
        return () =>
        {
            _all.Remove(blocker);
            stopListening();
        };
    }

    /// <summary>Whether going there has to wait for the user. If several components hold the page, one of them asks.</summary>
    public bool Hold(Address to, Action proceed)
    {
        if (_all.Find(blocker => blocker.Blocks(to)) is not { } holder) return false;
        holder.Ask(to, proceed);
        return true;
    }

    /// <summary>
    /// The same for the browser's back and forward buttons. They have already changed the address, so it's put back
    /// before the user is asked.
    /// </summary>
    public bool HoldMove(Visit from, Visit to)
    {
        var (returning, agreed) = (_returning, _agreed);
        (_returning, _agreed) = (null, null);
        if (returning is { } held)
        {
            // Somewhere else, if another script has added entries in between. Then the address wins.
            if (to.Entry.Key != from.Entry.Key) return false;
            if (!Hold(held.Target.Address, Proceed)) Proceed();
            return true;

            void Proceed()
            {
                _agreed = held.Target.Entry.Key;
                Window.History.Go(held.Steps);
            }
        }
        var steps = to.Entry.Position - from.Entry.Position;
        if (steps == 0 || to.Entry.Key == agreed || !_all.Exists(blocker => blocker.Blocks(to.Address))) return false;
        _returning = (to, steps);
        Window.History.Go(-steps);
        return true;
    }
}
