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
}
