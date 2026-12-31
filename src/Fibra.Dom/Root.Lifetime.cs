namespace Fibra;

/// <summary>What the app does with a root, from its first render to its end.</summary>
public sealed partial class Root
{
    private bool _isUnmounted;
    private bool _isReleased;

    /// <summary>Shows a tree in the element, or updates what it shows. State stays where the tree is the same.</summary>
    public void Render(Node? tree)
    {
        if (_isUnmounted) throw new InvalidOperationException("This root was unmounted. Create a new one to render again.");
        if (DevTools.IsSupported) Inspector?.Triggers?.Add(Inspector.Commit == 0 ? "First render" : "The app called Render");
        _transition.Discard();
        _failed = null;
        _tree.Pending = new[] { tree };
        _tree.IsDirty = true;
        Flush();
    }

    /// <summary>Removes everything, runs the cleanups, and lets go of the element. The root can't render again.</summary>
    public void Unmount()
    {
        if (_isUnmounted) return;
        Render(null);
        _isUnmounted = true;
        // Called from an effect, there's still something to render. Then it's done after that.
        if (!_isFlushing) Release();
    }

    private void Release()
    {
        if (_isReleased) return;
        _isReleased = true;
        _effects.Flush();
        _transition.End();
        Culture.Changed -= OnCultureChanged;
        _host.Release();
    }

    private void OnCultureChanged()
    {
        if (DevTools.IsSupported) Inspector?.Triggers?.Add("Another language");
        _renderAll = true;
        RequestFlush();
    }
}
