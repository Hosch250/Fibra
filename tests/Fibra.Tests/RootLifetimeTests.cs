namespace Fibra.Tests;

/// <summary>What a root does when something goes wrong around the components, and at its end.</summary>
public class RootLifetimeTests
{
    private readonly FakeHost _host = new();

    [Fact]
    public void A_commit_that_the_page_rejects_is_reported_and_finished()
    {
        List<string> log = [];
        List<Exception> unhandled = [];
        _host.Root.UnhandledError += unhandled.Add;
        _host.CommitError = new InvalidOperationException("no");
        var error = _host.CommitError;
        _host.Render(Probe.Create(() =>
        {
            UseLayoutEffect(() => log.Add("layout"), Deps.Once);
            UseEffect(() => log.Add("effect"), Deps.Once);
            return Html.p(null, "1");
        }));
        _host.Settle();
        Assert.Equal(["layout", "effect"], log);
        Assert.Same(error, Assert.Single(unhandled));
        Assert.Same(error, Assert.Single(_host.Errors));
        Assert.Equal("<b></b>", _host.Render(Html.b(null)));
    }

    [Fact]
    public void Unmounting_ends_the_root()
    {
        _host.Render(Html.p(null));
        _host.Root.Unmount();
        _host.Root.Unmount();
        Assert.Equal(("", 1), (_host.Html, _host.Releases));
        Assert.Throws<InvalidOperationException>(() => _host.Root.Render(Html.p(null)));
        Assert.Equal("", _host.Settle());
    }

    [Theory]
    [InlineData("event")]
    [InlineData("effect")]
    [InlineData("layout effect")]
    public void A_component_can_unmount_its_own_root(string where)
    {
        List<string> log = [];
        _host.Render(Probe.Create(() =>
        {
            UseEffect(() => () => log.Add("cleanup"), Deps.Once);
            if (where == "effect") UseEffect(_host.Root.Unmount, Deps.Once);
            if (where == "layout effect") UseLayoutEffect(_host.Root.Unmount, Deps.Once);
            return Html.button(new() { onClick = Html.onClick.Of(() => _host.Root.Unmount()) }, "end");
        }));
        _host.Settle();
        if (where == "event") _host.Click("end");
        Assert.Equal(("", 1), (_host.Settle(), _host.Releases));
        Assert.Equal(where == "layout effect" ? [] : ["cleanup"], log); // that one never ran
        Assert.Empty(_host.Errors);
    }

    [Fact]
    public void An_error_in_the_last_cleanup_is_reported()
    {
        var error = new InvalidOperationException("no");
        _host.Render(Probe.Create(() =>
        {
            UseEffect(() => () => throw error, Deps.Once);
            return "content";
        }));
        _host.Settle();
        _host.Root.Unmount();
        Assert.Same(error, Assert.Single(_host.Errors));
    }

    /// <param name="runs">How often the effect sets state before it stops.</param>
    [Theory]
    [InlineData(200, 1)]
    [InlineData(40, 0)]
    public void An_effect_that_keeps_setting_state_gets_one_warning(int runs, int warnings)
    {
        _host.Render(Probe.Create(() =>
        {
            var (n, setN) = UseState(0);
            void Next() { if (n < runs) setN(n + 1); }
            UseEffect(Next, Deps.None);
            return n;
        }));
        Assert.Equal($"{runs}", _host.Settle());
        Assert.Equal(warnings, _host.Warnings.Count(w => w.Contains("<Probe>")));
    }
}
