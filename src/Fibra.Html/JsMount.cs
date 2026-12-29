using Fibra.Browser;

namespace Fibra;

/// <summary>
/// A module on its element, from loading it to unmounting it. Loading and mounting take time, and meanwhile the props can
/// change and the component can go away.
/// </summary>
internal sealed class JsMount(IJsRuntime runtime, IComponentInstance owner, Action<string, JsMessage> receive)
{
    private readonly TaskCompletionSource<IJsComponent> _component = new();
    private JsMessage? _shown;
    private JsMessage? _latest;
    private bool _isUnmounted;

    /// <summary>Done once the module has mounted.</summary>
    public Task<IJsComponent> Component => _component.Task;

    public async void Start(string module, IJsObject element)
    {
        try
        {
            var loaded = await runtime.ImportAsync(module);
            if (_isUnmounted) return;
            var props = _latest!;
            var component = await runtime.MountAsync(loaded, element, props, (name, data) => { if (!_isUnmounted) receive(name, data); });
            if (_isUnmounted)
            {
                component.Unmount();
                return;
            }
            _shown = props;
            Update(component);
            _component.SetResult(component);
        }
        catch (Exception error) { Fail(error); }
    }

    /// <summary>The module gets them now, or when it has mounted.</summary>
    public void Show(JsMessage props)
    {
        _latest = props;
        if (Component.IsCompletedSuccessfully) Update(Component.Result);
    }

    public void Unmount()
    {
        _isUnmounted = true;
        if (Component.IsCompletedSuccessfully) Component.Result.Unmount();
        else _component.TrySetCanceled();
    }

    private void Update(IJsComponent component)
    {
        if (_latest!.Equals(_shown)) return;
        _shown = _latest;
        component.Update(_latest);
    }

    private void Fail(Exception error)
    {
        _component.TrySetException(error);
        // What's on the page now has nothing to do with it.
        if (_isUnmounted) owner.ReportUnhandled(error);
        else owner.ReportError(error);
    }
}
