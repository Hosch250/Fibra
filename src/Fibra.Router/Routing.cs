namespace Fibra;

/// <summary>The router's hooks. They need a Router around the component.</summary>
public static class Routing
{
    /// <summary>The current address. The component renders again when it changes.</summary>
    public static Address UseAddress() => AddressContext.Use();

    /// <summary>For going somewhere without a link, such as after saving a form.</summary>
    public static Navigation UseNavigation() => NavigationContext.Use();

    /// <summary>
    /// Holds the page, for example while it has unsaved changes. When the user wants to leave, it returns where to, so that
    /// the component can ask them. For closing the tab, reloading and links to other sites, the browser asks.
    /// </summary>
    /// <param name="when">Whether there's a reason to ask now.</param>
    /// <param name="leaves">Which addresses are away from here. Without it, all but those that only change the query or the hash.</param>
    public static BlockedNavigation? UseBlocker(bool when, Func<Address, bool>? leaves = null)
    {
        var navigation = UseNavigation();
        var address = UseAddress();
        var (blocked, setBlocked) = UseState<BlockedNavigation?>(null);
        var isAway = UseRef<Func<Address, bool>>();

        UseLayoutEffect(() => isAway.Current = leaves ?? (to => !to.IsSamePage(address)), Deps.None);
        UseLayoutEffect(() => when ? navigation.Block(new(to => isAway.Current!(to), Ask)) : null, [navigation, when]);
        return when ? blocked : null;

        void Ask(Address to, Action proceed) => setBlocked(new(to, () => { setBlocked(null); proceed(); }, () => setBlocked(null)));
    }

    internal static InvalidOperationException NoRouter() =>
        new("Link and the hooks of Routing only work inside a <Router>. Put one around the app.");
}

internal sealed partial class AddressContext : Context<Address>
{
    public static Address Default => throw Routing.NoRouter();
}

internal sealed partial class NavigationContext : Context<Navigation>
{
    public static Navigation Default => throw Routing.NoRouter();
}
