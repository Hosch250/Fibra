namespace Fibra.Tests;

/// <summary>A module that takes its time, while the component changes or goes away.</summary>
public class JsMountTests : IJsComponent, IComponentInstance
{
    private readonly TaskCompletionSource<IJsComponent> _mounting = new();
    private readonly List<string> _log = [];
    private readonly JsMount _mount;

    public JsMountTests()
    {
        _mount = new(new SlowRuntime(this), this, (name, _) => _log.Add($"event {name}"));
        _mount.Show(new("1", []));
    }

    /// <summary>Without xUnit's context, what waits for the module goes on as soon as it's there.</summary>
    private void Start()
    {
        SynchronizationContext.SetSynchronizationContext(null);
        _mount.Start("a.js", new FakeObject());
    }

    [Fact]
    public async Task Props_that_change_meanwhile_come_once_it_has_mounted()
    {
        Start();
        _mount.Show(new("2", []));
        _mount.Show(new("3", []));
        Assert.Equal(["mount 1"], _log);
        _mounting.SetResult(this);
        await _mount.Ready;
        Assert.Equal(["mount 1", "update 3"], _log);
        _mount.Show(new("3", []));
        Assert.Equal(2, _log.Count);
    }

    [Fact]
    public async Task What_mounts_too_late_is_unmounted()
    {
        Start();
        var command = _mount.CallAsync("a", new("[]", []));
        _mount.Unmount();
        await Assert.ThrowsAsync<ComponentGoneException>(() => command);
        _mounting.SetResult(this);
        Assert.Equal(["mount 1", "unmount"], _log);
    }

    [Fact]
    public async Task A_module_whose_first_update_fails_is_still_unmounted()
    {
        Start();
        _mount.Show(new("bad", []));
        _mounting.SetResult(this);
        Assert.Equal(["mount 1", "update bad", "error bad"], _log);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _mount.Ready);
        _mount.Unmount();
        Assert.Equal("unmount", _log[^1]);
    }

    [Fact]
    public async Task A_failure_reaches_the_boundary_and_waiting_commands()
    {
        Start();
        _mounting.SetException(new InvalidOperationException("x"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _mount.Ready);
        Assert.Equal(["mount 1", "error x"], _log);
    }

    [Fact]
    public void A_failure_after_unmounting_leaves_the_page()
    {
        Start();
        _mount.Unmount();
        _mounting.SetException(new InvalidOperationException("x"));
        Assert.Equal(["mount 1", "unhandled x"], _log);
    }

    void IJsComponent.Update(JsMessage props)
    {
        _log.Add($"update {props.Json}");
        if (props.Json == "bad") throw new InvalidOperationException("bad");
    }

    void IJsComponent.Unmount() => _log.Add("unmount");
    Task<JsMessage> IJsComponent.CallAsync(string command, JsMessage arguments) => throw new NotSupportedException();

    TransitionLane? IComponentInstance.BeginUpdate() => throw new NotSupportedException();
    void IComponentInstance.RequestUpdate() => throw new NotSupportedException();
    void IComponentInstance.RequestTransition(TransitionLane lane, Action? finish) => throw new NotSupportedException();
    void IComponentInstance.AfterCommit(Action action) => throw new NotSupportedException();
    T IComponentInstance.Keep<T>(Func<T> create) => throw new NotSupportedException();
    void IComponentInstance.ContinueAfterLoading(Task data) => throw new NotSupportedException();
    void IComponentInstance.ReportError(Exception error) => _log.Add($"error {error.Message}");
    void IComponentInstance.ReportUnhandled(Exception error) => _log.Add($"unhandled {error.Message}");

    private sealed class SlowRuntime(JsMountTests test) : FakeRuntime
    {
        public override Task<IJsObject> ImportAsync(string address) => Task.FromResult<IJsObject>(new FakeObject());
        public override Task<IJsComponent> MountAsync(IJsObject module, IJsObject element, JsMessage props, Action<string, JsMessage> onEvent)
        {
            test._log.Add($"mount {props.Json}");
            return test._mounting.Task;
        }
    }
}
