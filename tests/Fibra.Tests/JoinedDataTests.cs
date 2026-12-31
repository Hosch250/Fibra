namespace Fibra.Tests;

/// <summary>A UseTask whose function reads several queries.</summary>
public class JoinedDataTests : QueryTestBase
{
    private int _runs;

    private Element Both(string first, string second) => Probe.Create(() =>
    {
        var (a, b) = UseTask(async (data, _) =>
        {
            _runs++;
            var a = data.Get(_query, first);
            var b = data.Get(_query, second);
            return (await a, await b);
        }, [first, second]);
        return Html.i(null, a, b);
    });

    private string Show(Node? node)
    {
        _host.Render(node);
        return _host.Settle();
    }

    [Fact]
    public void It_loads_at_once_and_follows_each_query()
    {
        Assert.Equal("loading ", Show(Loading(Both("a", "b"))));
        Assert.Equal(["a", "b"], _server.Asked);
        Assert.Equal("loading ", Answer("b"));
        Assert.Equal("<i><a><b></i>", Answer("a"));
        Assert.Equal(1, _runs);

        _query.Invalidate("b");
        Assert.Equal("<i><a><b></i>", _host.Settle());
        Assert.Equal("<i><a>new</i>", Answer("b", "new"));
        Assert.Equal(["a", "b", "b"], _server.Asked);
        _query.Invalidate();
        Assert.Equal("<i>newa new</i>", Answer("a", "newa "));
        Assert.Equal("<i>newa newb</i>", Answer("b", "newb"));
        Assert.Equal(4, _runs);
    }

    [Fact]
    public void Equal_data_does_not_run_it_again()
    {
        Show(Loading(Both("a", "a")));
        Answer("a");
        _query.Invalidate("a");
        Answer("a");
        Assert.Equal(1, _runs);
    }

    [Fact]
    public void It_shares_with_other_components()
    {
        Show(Fragment.Create([Loading(Data("a")), Loading(Both("a", "b"))]));
        Assert.Equal(["a", "b"], _server.Asked);
        Answer("a");
        Assert.Equal("<b><a></b><i><a><b></i>", Answer("b"));
        _query.Invalidate("a");
        Assert.Equal("<b>new</b><i>new<b></i>", Answer("a", "new"));
    }

    [Fact]
    public void Data_that_changes_while_other_data_loads_is_not_missed()
    {
        Show(Loading(Both("a", "b")));
        Answer("a", "old");
        _query.Invalidate("a");
        Assert.Equal("<i>old<b></i>", Answer("b"));
        Assert.Equal("<i>new<b></i>", Answer("a", "new"));
    }

    [Fact]
    public void A_key_can_come_from_another_query()
    {
        Show(Loading(Probe.Create(() => UseTask(async (data, _) =>
        {
            var key = await data.Get(_query, "user");
            return await data.Get(_query, key);
        }, Deps.Once))));
        Answer("user", "ana");
        Assert.Equal("<ana>", Answer("ana"));
        _query.Invalidate("user");
        Assert.Equal("<ana>", Answer("user", "bob"));
        Assert.Equal("<bob>", Answer("bob"));
        // It doesn't use the old one anymore.
        _query.Invalidate("ana");
        Assert.Empty(_server.Open);
        _query.Invalidate("bob");
        Assert.Equal("new", Answer("bob", "new"));
    }

    [Fact]
    public void Changes_during_a_run_lead_to_another_one()
    {
        var plain = new FakeServer();
        Show(Loading(Probe.Create(() => UseTask(async (data, cancel) => await data.Get(_query, "a") + await plain.Get("p", cancel), Deps.Once))));
        Answer("a", "1");
        plain.Answer("p");
        Assert.Equal("1<p>", _host.Settle());
        _query.Invalidate("a");
        Answer("a", "2");
        _query.Invalidate("a");
        Answer("a", "3");
        plain.Answer("p");
        Assert.Equal("2<p>", _host.Settle());
        plain.Answer("p");
        Assert.Equal("3<p>", _host.Settle());
        Assert.Empty(plain.Open);

        // A failed run keeps the old value, and doesn't hide a change that came meanwhile.
        _query.Invalidate("a");
        Answer("a", "4");
        _query.Invalidate("a");
        Answer("a", "5");
        plain.Fail("p");
        Assert.Equal("3<p>", _host.Settle());
        Assert.Equal("no p", Assert.Single(_host.Errors).Message);
        plain.Answer("p");
        Assert.Equal("5<p>", _host.Settle());

        // What still runs ends with the component.
        _query.Invalidate("a");
        Answer("a", "6");
        Show((Node?)null);
        Assert.Equal(["p"], plain.Cancelled);
        plain.Close();
        _query.Invalidate("a");
        Assert.Empty(_server.Open);
        Assert.Single(_host.Errors);
    }

    [Fact]
    public void An_error_goes_to_the_boundary_and_a_retry_loads_only_what_is_missing()
    {
        Show(ErrorBoundary.Create((error, reset) => Html.button(new() { onClick = Html.onClick.Of(reset) }, error.Message), _ => { }, children: [Loading(Both("a", "b"))]));
        Answer("b");
        _server.Fail("a");
        Assert.Equal("<button>no a</button>", _host.Settle());
        _host.Dispatch(_host.All("button").First(), "click");
        Assert.Equal("loading ", _host.Settle());
        Assert.Equal(["a", "b", "a"], _server.Asked);
        Assert.Equal("<i><a><b></i>", Answer("a"));
    }

    [Fact]
    public void Leaving_cancels_what_it_waits_for()
    {
        Show(Loading(Both("a", "b")));
        Show((Node?)null);
        Assert.Equal(["a", "b"], _server.Cancelled.Order());
        _server.Close();
    }

    [Fact]
    public void A_transition_keeps_the_old_data_and_loads_once()
    {
        Setter<string> setKey = null!;
        Show(Probe.Create(() =>
        {
            (var key, setKey) = UseState("b");
            return Loading(Fragment.Create([Both("a", key)], key: key));
        }));
        Answer("a");
        Answer("b");
        StartTransition(() => setKey("c"));
        Assert.Equal("<i><a><b></i>", _host.Settle());
        Assert.Equal("<i><a><c></i>", Answer("c"));
        Assert.Equal(["a", "b", "c"], _server.Asked);
        Assert.Equal(2, _runs);
        _query.Invalidate("c");
        Assert.Equal("<i><a>new</i>", Answer("c", "new"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Clearing_loads_all_of_it_again(bool isOnPage)
    {
        Show(Loading(Both("a", "b")));
        Answer("a", "old");
        if (isOnPage) Answer("b", "old");
        Query.Clear();
        Assert.Equal("loading ", _host.Settle());
        // The cancelled request for b is still there when it wasn't answered.
        if (!isOnPage) _server.Answer("b", "old");
        Answer("a", "new a ");
        Assert.Equal("<i>new a new b </i>", Answer("b", "new b "));
        _query.Invalidate("a");
        Assert.Equal("<i>a new b </i>", Answer("a", "a "));
        Assert.Empty(_host.Errors);
        _server.Close();
    }

    [Fact]
    public void It_needs_deps()
    {
        Show(Probe.Create(() => UseTask((data, _) => data.Get(_query, "a"), Deps.None)));
        Assert.IsType<ArgumentException>(Assert.Single(_host.Errors));
    }
}
