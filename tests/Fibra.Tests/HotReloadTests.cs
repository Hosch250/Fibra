namespace Fibra.Tests;

/// <summary>What stays on the page when the code changes. "dotnet watch" itself is tested in tests/browser.</summary>
public class HotReloadTests
{
    private readonly FakeHost _host = new();
    private readonly List<string> _log = [];

    /// <summary>A component whose code a test can change.</summary>
    [Component]
    private sealed class Edited : IComponent<Edited.Props>
    {
        public sealed record Props : PropsBase;

        public static Func<Node?> Body { get; set; } = null!;
        public static string Hooks { get; set; } = "";

        public static string HookSignature => Hooks;
        public static Node? Render(Props props) => Body();
        public static Element Create() => new ComponentElement<Edited, Props>(new(), null);
    }

    private static class Helper;

    private string Edit(Func<Node?> body, string hooks = "", Type? changed = null)
    {
        (Edited.Body, Edited.Hooks) = (body, hooks);
        _host.Root.Reload([changed ?? typeof(Edited)]);
        return _host.Settle();
    }

    private string Start(Func<Node?> body, Func<Node?, Node?>? around = null)
    {
        (Edited.Body, Edited.Hooks) = (body, "");
        _host.Render(around is null ? Edited.Create() : around(Edited.Create()));
        return _host.Settle();
    }

    private static Func<Node?> Counter(string label) => () =>
    {
        var (count, setCount) = UseState(0);
        return Html.button(new() { onClick = Html.onClick.Of(() => setCount(count + 1)) }, $"{label}{count}");
    };

    [Fact]
    public void State_and_nodes_stay()
    {
        Start(Counter("a"));
        _host.Click("a0");
        var button = _host.Find("button");
        Assert.Equal("<button>b1</button>", Edit(Counter("b")));
        Assert.Same(button, _host.Find("button"));
        _host.Click("b1");
        Assert.Equal("<button>b2</button>", _host.Settle());
    }

    [Fact]
    public void An_edited_component_loads_its_data_again()
    {
        var loads = 0;
        Func<Node?> Body(string label) => () => $"{label}{UseTask(() => Task.FromResult(++loads), Deps.Once)}";
        Assert.Equal("a1", Start(Body("a")));
        Assert.Equal("b2", Edit(Body("b")));
    }

    [Fact]
    public void Only_a_component_with_other_hooks_starts_over()
    {
        Start(Counter("a"), child => Html.div(null, Item.Create("item", _log), child));
        _host.Click("a0");
        _host.Click("item");
        Assert.Equal("<div><button>item1</button><button>b0</button></div>", Edit(Counter("b"), "other"));
        Assert.Equal(["mount item"], _log);
    }

    /// <summary>In a custom hook, which the signature doesn't show.</summary>
    [Fact]
    public void Hooks_that_changed_without_a_new_signature_start_over_too()
    {
        Start(Counter("a"));
        _host.Click("a0");
        Assert.Equal("<button>b0</button>", Edit(() => { UseRef(1); return Counter("b")(); }));
        _host.Click("b0");
        Assert.Equal("<button>c0</button>", Edit(Counter("c")));
        Assert.Empty(_host.Errors);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Edited_effects_and_memoized_values_run_again(bool isElsewhere)
    {
        Func<Node?> Body(string text) => () =>
        {
            UseEffect(() => { _log.Add("run " + text); return () => _log.Add("end " + text); }, Deps.Once);
            return UseMemo(() => text, Deps.Once);
        };
        Assert.Equal("a", Start(Body("a")));
        Assert.Equal("b", Edit(Body("b"), changed: isElsewhere ? typeof(Probe) : null));
        Assert.Equal(["run a", "end a", "run b"], _log);
    }

    [Fact]
    public void Effects_of_other_components_do_not_run_again()
    {
        Start(() => "a", child => Html.div(null, Item.Create("item", _log), child));
        Assert.Equal("<div><button>item</button>b</div>", Edit(() => "b"));
        Assert.Equal(["mount item"], _log);
    }

    private Func<Node?, Node?> InBoundary => child => ErrorBoundary.Create((error, reset) => $"caught {error.Message}", children: Children.Create([child]));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void After_an_error_the_state_is_back(bool hasBoundary)
    {
        Func<Node?> Body(bool fails) => () =>
        {
            var (count, setCount) = UseState(0);
            UseEffect(() => { _log.Add("run"); return () => _log.Add("end"); }, Deps.Once);
            if (fails && count == 2) throw new FormatException("no");
            return Html.button(new() { onClick = Html.onClick.Of(() => setCount(count + 1)) }, count);
        };
        Start(Body(fails: true), child => Html.div(null, Item.Create("item"), hasBoundary ? InBoundary(child) : child));
        _host.Click("item");
        _host.Click("0");
        _host.Click("1");
        Assert.Equal(hasBoundary ? "<div><button>item1</button>caught no</div>" : "", _host.Settle());
        Assert.Equal("<div><button>item1</button><button>2</button></div>", Edit(Body(fails: false)));
        Assert.Equal(["run", "end", "run"], _log);
        _host.Click("2");
        Assert.Equal("<div><button>item1</button><button>3</button></div>", _host.Settle());
        Assert.Equal(hasBoundary ? 0 : 1, _host.Errors.Count);
    }

    [Fact]
    public void An_error_from_an_edit_keeps_the_state_until_the_next_one()
    {
        Start(Counter("a"), InBoundary);
        _host.Click("a0");
        Assert.Equal("caught no", Edit(() => throw new FormatException("no")));
        Assert.Equal("caught still", Edit(() => { UseState(0); throw new FormatException("still"); }));
        Assert.Equal("<button>b1</button>", Edit(Counter("b")));
        Assert.Equal("<button>c0</button>", Edit(Counter("c"), "other"));
    }

    [Fact]
    public void A_component_that_failed_on_its_first_render_gets_all_of_its_hooks()
    {
        Assert.Equal("caught no", Start(() => { UseState(0); throw new FormatException("no"); }, InBoundary));
        Assert.Equal("ok", Edit(() => { UseState(0); UseRef(1); return "ok"; }));
    }

    [Fact]
    public void Trying_again_without_an_edit_starts_over()
    {
        Action? again = null;
        var fails = false;
        Start(() =>
        {
            var (count, setCount) = UseState(0);
            if (fails) throw new FormatException("no");
            return Html.button(new() { onClick = Html.onClick.Of(() => setCount(count + 1)) }, count);
        }, child => ErrorBoundary.Create((_, reset) => { again = reset; return "caught"; }, children: Children.Create([child])));
        fails = true;
        _host.Click("0");
        Assert.Equal("caught", _host.Settle());
        fails = false;
        again!();
        Assert.Equal("<button>0</button>", _host.Settle());
    }

    [Fact]
    public void Refs_portals_and_nested_boundaries_come_back()
    {
        var target = new FakeNode { Tag = "aside" };
        var box = new Ref<Browser.HtmlElement>();
        var fails = false;
        Start(() => fails ? throw new FormatException("no") : "text", child => ErrorBoundary.Create((_, _) => "outer", children: Children.Create(
        [
            Portal.Create(new(target), [Item.Create("item")]),
            Html.p(new() { @ref = box }, InBoundary(child)),
        ])));
        _host.Click("item");
        fails = true;
        Assert.Equal("<p>caught no</p>", Edit(Edited.Body));
        fails = false;
        Assert.Equal("<p>text</p>", Edit(Edited.Body));
        Assert.Equal("item1", target.InnerText);
        Assert.NotNull(box.Current);
    }
}
