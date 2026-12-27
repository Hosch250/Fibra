namespace Fibra;

/// <summary>
/// Moves the focus to a new page, as the browser does when it loads one. Otherwise it stays on the link, or is lost with
/// it, and a screen reader says nothing.
/// </summary>
internal sealed class PageFocus
{
    /// <summary>The page's heading says best where the user is. A page that is still loading may have none yet.</summary>
    private static readonly string[] Targets = ["main h1", "main", "h1"];

    private Address? _shown;
    private DomElement? _before;

    /// <summary>Call it before the page changes.</summary>
    public void Remember() => _before = Document.ActiveElement;

    /// <summary>Call it once the page is in place. It does nothing on the first one, which the browser has loaded.</summary>
    public void MoveTo(Visit visit)
    {
        var (from, to) = (_shown, visit.Address);
        _shown = to;
        if (from is null || visit.Scroll == ScrollTo.Nothing || HasFocusOfItsOwn()) return;

        var isNewPage = !from.IsSamePage(to);
        // Also within a page, so that a link such as "Skip to the content" does that.
        if (to.Hash != "" && (isNewPage || to.Hash != from.Hash) && Document.GetElementById(to.Hash) is { } named && Focus(named)) return;
        if (isNewPage) Targets.Select(Document.QuerySelector).OfType<DomElement>().Any(Focus);
    }

    /// <summary>Whether the new page has already focused something, such as its first text box.</summary>
    private bool HasFocusOfItsOwn() =>
        Document.ActiveElement is { } active && !active.Equals(_before) && !active.Equals(Document.Body);

    /// <summary>False when it can't have the focus, for example because it's hidden.</summary>
    private static bool Focus(DomElement element)
    {
        element.Handle.Call("focus", Js.Object(("preventScroll", true)));
        if (element.Equals(Document.ActiveElement)) return true;
        if (element.HasAttribute("tabindex")) return false;

        // Lets code focus it. For the user it stays ordinary text: it goes away again with the focus.
        element.SetAttribute("tabindex", "-1");
        element.Handle.Call("focus", Js.Object(("preventScroll", true)));
        if (!element.Equals(Document.ActiveElement))
        {
            element.RemoveAttribute("tabindex");
            return false;
        }
        element.Listen("blur", _ => element.RemoveAttribute("tabindex"), new() { Once = true });
        return true;
    }
}
