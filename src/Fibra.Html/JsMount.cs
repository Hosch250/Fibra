using Fibra.Browser;

namespace Fibra;

/// <summary>
/// A module on its element, from loading it to unmounting it. Loading and mounting take time, and meanwhile the props can
/// change and the component can go away.
/// </summary>
internal sealed class JsMount(IJsRuntime runtime, IComponentInstance owner, Action<string, JsMessage> receive)
{
    private readonly TaskCompletionSource _ready = new();
    private IJsComponent? _component;
    private JsMessage? _shown;
    private JsMessage? _latest;
    private bool _isUnmounted;

    /// <summary>Done once the module has mounted and has the latest props.</summary>
    public Task Ready => _ready.Task;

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
            (_component, _shown) = (component, props);
            Update(component);
            _ready.SetResult();
        }
        catch (Exception error) { Fail(error); }
    }

    /// <summary>The module gets them now, or when it has mounted.</summary>
    public void Show(JsMessage props)
    {
        _latest = props;
        if (_component is { } component) Update(component);
    }

    /// <summary>Waits until the module has mounted.</summary>
    public async Task<JsMessage> CallAsync(string command, JsMessage arguments)
    {
        await Ready;
        // It can have gone since then, if the caller has kept its JsCommands.
        if (_isUnmounted) throw new ComponentGoneException();
        return await _component!.CallAsync(command, arguments);
    }

    public void Unmount()
    {
        _isUnmounted = true;
        _ready.TrySetException(new ComponentGoneException());
        _component?.Unmount();
    }

    private void Update(IJsComponent component)
    {
        if (_latest!.Equals(_shown)) return;
        _shown = _latest;
        component.Update(_latest);
    }

    private void Fail(Exception error)
    {
        _ready.TrySetException(error);
        // What's on the page now has nothing to do with it.
        if (_isUnmounted) owner.ReportUnhandled(error);
        else owner.ReportError(error);
    }
}
