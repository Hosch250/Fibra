namespace Fibra.Testing.Pages;

/// <summary>Dragging with the mouse, as HTML's drag and drop does it.</summary>
internal sealed partial class UserActions
{
    /// <summary>Drags what's under the mouse to another element, and lets go there.</summary>
    public void Drag(PageNode from, PageNode to)
    {
        var source = from.Path.FirstOrDefault(IsDraggable) ?? throw new InvalidOperationException(
            $"{HtmlWriter.OpenTag(from)} can't be dragged. It needs draggable={{true}}, or to be in an element that has it. If the app drags with pointer or mouse events instead, send those with Fire.");
        Hover(from);
        Fire(from, new("pointerdown") { ["buttons"] = 1 });
        var canStart = Fire(from, new("mousedown") { ["buttons"] = 1, ["detail"] = 1 });
        var data = new PageDataTransfer([]);
        if (!canStart || !FireDrag(source, "dragstart", data, DataAccess.Write))
        {
            // Then it's an ordinary move of the mouse.
            Hover(to);
            Fire(to, new("pointerup"));
            Fire(to, new("mouseup") { ["detail"] = 1 });
            return;
        }
        // From here on, there are no events of the mouse.
        Fire(from, new("pointercancel"));
        FireDrag(source, "drag", data);
        var isWanted = Enter(from, null, data);
        if (to != from)
        {
            FireDrag(source, "drag", data);
            isWanted = Enter(to, from, data);
        }
        var effect = isWanted ? data.Effect : null;
        if (effect is null) FireDrag(to, "dragleave", data);
        else FireDrag(to, "drop", data, DataAccess.Read);
        data.End(effect);
        FireDrag(source, "dragend", data);
        if (to.Top == page.Document.Body.Top) Hover(to);
    }

    /// <summary>Drags files from outside of the browser.</summary>
    public void DropFiles(PageNode to, IReadOnlyList<PageBlob> files)
    {
        var data = new PageDataTransfer(files);
        if (Enter(to, null, data))
        {
            // The app can also refuse them, with dropEffect = "none".
            if (data.Effect is null) FireDrag(to, "dragleave", data);
            else if (FireDrag(to, "drop", data, DataAccess.Read)) TakeFiles(to, files);
        }
        else TakeFiles(to, files);
    }

    /// <summary>What the browser does with files that the app doesn't handle.</summary>
    private void TakeFiles(PageNode node, IReadOnlyList<PageBlob> files)
    {
        if (node is not { Tag: "input", Type: "file" }) throw new InvalidOperationException(
            "The browser would leave the app and open the file. Call e.PreventDefault() in onDragOver and in onDrop.");
        Upload(node, files);
    }

    /// <summary>Moves what's dragged over an element, coming from another one. Returns whether a handler of "dragover" allows a drop.</summary>
    private bool Enter(PageNode node, PageNode? last, PageDataTransfer data)
    {
        data.SuggestEffect();
        FireDrag(node, "dragenter", data);
        if (last is not null) FireDrag(last, "dragleave", data);
        data.SuggestEffect();
        return !FireDrag(node, "dragover", data);
    }

    private bool FireDrag(PageNode node, string type, PageDataTransfer data, DataAccess access = DataAccess.None)
    {
        data.Access = access;
        try { return Fire(node, new(type) { ["dataTransfer"] = data }); }
        finally { data.Access = DataAccess.None; }
    }

    /// <summary>Links and images are draggable on their own.</summary>
    private static bool IsDraggable(PageNode node) => node.Attribute("draggable") is { } value ? value == "true"
        : node.Tag == "img" || (node.Tag == "a" && node.Attributes.ContainsKey("href"));
}
