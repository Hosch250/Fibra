namespace MenuSample;

/// <summary>Moves through a menu with the keyboard.</summary>
internal static class MenuKeys
{
    public static IReadOnlyList<HtmlElement> Items(DomElement menu) =>
        [.. menu.QuerySelectorAll("[role=menuitem]").Select(item => item.As<HtmlElement>())];

    /// <summary>The item that a key leads to. Null for other keys. After the last item comes the first.</summary>
    public static HtmlElement? Target(DomElement menu, string key)
    {
        var items = Items(menu);
        if (items.Count == 0) return null;
        var current = items.ToList().FindIndex(item => item.Matches(":focus"));
        return key switch
        {
            "ArrowDown" => items[(current + 1) % items.Count],
            "ArrowUp" => items[current <= 0 ? ^1 : current - 1],
            "Home" => items[0],
            "End" => items[^1],
            _ => null
        };
    }
}
