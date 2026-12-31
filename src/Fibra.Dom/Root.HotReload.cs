namespace Fibra;

/// <summary>Hot reload (spec 6.5): renders everything with the new code, and keeps the state where the hooks are the same.</summary>
public sealed partial class Root
{
    /// <summary>Null when hot reload has changed nothing since the last render.</summary>
    private CodeEdits? _edits;
    /// <summary>What the app rendered, and its first fiber, after an error has emptied the page.</summary>
    private (object Pending, Fiber Child)? _failed;

    /// <param name="types">Those with changed code. Null when that isn't known.</param>
    internal void Reload(Type[]? types)
    {
        (_edits ??= new()).Add(types);
        if (DevTools.IsSupported) Inspector?.Triggers?.Add("Hot reload");
        _renderAll = true;
        RequestFlush();
    }

    /// <summary>Returns whether there were edits.</summary>
    private bool ApplyEdits()
    {
        if (_edits is not { } edits) return false;
        _edits = null;
        // The edit may have corrected the error.
        if (_failed is { } failed)
        {
            (_tree.Pending, _failed) = (failed.Pending, null);
            CodeEdits.Restore(_tree, failed.Child);
        }
        edits.Apply(_tree);
        return true;
    }
}
