namespace Fibra.Tests;

/// <summary>A module in the renderer.</summary>
[Collection("Js.Runtime")]
public class JsComponentTests
{
    private readonly FakeHost _host = new();
    private readonly List<string> _log = [];

    private static class Helper;

    public JsComponentTests() => Js.Runtime = new LoggingRuntime(_log);

    [Fact]
    public void Hot_reload_of_other_code_keeps_it()
    {
        SynchronizationContext.SetSynchronizationContext(null);
        _host.Render(JsComponent.Create("a.js"));
        _host.Root.Reload([typeof(Helper)]);
        _host.Settle();
        Assert.Equal(["mount"], _log);
    }

    [Fact]
    public void Leaving_the_page_while_a_command_waits_is_no_error()
    {
        SynchronizationContext.SetSynchronizationContext(null);
        Js.Runtime = new LoggingRuntime(_log) { Loading = new() };
        var commands = new Ref<JsCommands>();
        _host.Render(Html.p(null, Html.button(new() { onClick = Html.onClick.Of(() => commands.Current?.Call("bold")) }, "Bold"), JsComponent.Create("a.js", @ref: commands)));
        _host.Click("Bold");
        _host.Render(null);
        Assert.Empty(_host.Errors);
        Assert.Empty(_log);
    }

    private sealed class LoggingRuntime(List<string> log) : FakeRuntime
    {
        public TaskCompletionSource<IJsObject>? Loading { get; init; }

        public override Task<IJsObject> ImportAsync(string address) => Loading?.Task ?? Task.FromResult<IJsObject>(new FakeObject());
        public override Task<IJsComponent> MountAsync(IJsObject module, IJsObject element, JsMessage props, Action<string, JsMessage> onEvent)
        {
            log.Add("mount");
            return Task.FromResult<IJsComponent>(new Mounted(log));
        }
    }

    private sealed class Mounted(List<string> log) : IJsComponent
    {
        public void Update(JsMessage props) => log.Add("update");
        public Task<JsMessage> CallAsync(string command, JsMessage arguments) => throw new NotSupportedException();
        public void Unmount() => log.Add("unmount");
    }
}
