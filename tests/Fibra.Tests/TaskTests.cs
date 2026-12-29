namespace Fibra.Tests;

/// <summary>UseTask: data that a component waits for.</summary>
public class TaskTests
{
    /// <summary>Stops after every fiber, so that a test can do something in between.</summary>
    private readonly FakeHost _host = new() { Tick = TimeSpan.FromMilliseconds(5) };
    private readonly FakeServer _server = new();
    private Setter<string> _setKey = null!;
    private Setter<int> _setOther = null!;
    private TransitionStarter _start = null!;

    public TaskTests() => OneThread.Use();

    /// <summary>Without a key, another one in the same place is the same component with new deps.</summary>
    private Node? Data(string key) => Probe.Create(() => UseTask(ct => _server.Get(key, ct), [key]));

    /// <summary>Shows "pending other content", where the content depends on the key.</summary>
    private string RenderPage(Func<string, Node?> content) => _host.Render(ErrorBoundary.Create(
        (error, reset) => Html.button(new() { onClick = Html.onClick.Of(reset) }, error.Message), _ => { }, children: [Probe.Create(() =>
        {
            (var key, _setKey) = UseState("a");
            (var other, _setOther) = UseState(0);
            (var isPending, _start) = UseTransition();
            return Fragment.Create([isPending ? "pending " : "", $"{other} ", Suspense.Create(fallback: "loading", children: [content(key)])]);
        })]));

    private string Answer(string key)
    {
        _server.Answer(key);
        return _host.Settle();
    }

    [Fact]
    public void Shows_the_fallback_and_then_the_data()
    {
        Assert.Equal("0 loading", RenderPage(Data));
        _setOther(1);
        Assert.Equal("1 loading", _host.Settle());
        Assert.Equal("1 <a>", Answer("a"));
        _setOther(2);
        Assert.Equal("2 <a>", _host.Settle());
        Assert.Equal(["a"], _server.Asked);
        Assert.Empty(_server.Cancelled);
    }

    [Fact]
    public void Data_that_is_there_already_needs_no_fallback()
    {
        List<string> pages = [];
        RenderPage(_ => Probe.Create(() => { pages.Add("render"); return UseTask(() => Task.FromResult("now"), Deps.Once); }));
        Assert.Equal("0 now", _host.Html);
        Assert.Single(pages);
    }

    [Fact]
    public void New_deps_cancel_the_old_load_and_show_the_fallback()
    {
        RenderPage(Data);
        _setKey("b");
        Assert.Equal("0 loading", _host.Settle());
        Assert.Equal(["a"], _server.Cancelled);
        _server.Answer("a"); // too late
        Assert.Equal("0 loading", _host.Settle());
        Assert.Equal("0 <b>", Answer("b"));
        Assert.Equal(["a", "b"], _server.Asked);
    }

    [Fact]
    public void A_transition_keeps_the_old_data_until_the_new_is_there()
    {
        RenderPage(Data);
        Answer("a");
        _start(() => _setKey("b"));
        Assert.Equal("pending 0 <a>", _host.Settle());
        Assert.False(_host.HasTransition);
        _setOther(1);
        Assert.Equal("pending 1 <a>", _host.Settle());
        _start(() => _setKey("c"));
        Assert.Equal("pending 1 <a>", _host.Settle());
        Assert.Equal(["b"], _server.Cancelled);
        Assert.Equal("1 <c>", Answer("c"));
        Assert.Equal(["a", "b", "c"], _server.Asked);
        _server.Close();
    }

    [Fact]
    public void Going_back_during_a_transition_needs_no_new_load()
    {
        RenderPage(Data);
        Answer("a");
        _start(() => _setKey("b"));
        _host.Settle();
        _start(() => _setKey("a"));
        Assert.Equal("0 <a>", _host.Settle());
        Assert.Equal(["a", "b"], _server.Asked);
        Assert.Equal(["b"], _server.Cancelled);
        _server.Close();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_new_component_in_a_transition_loads_once(bool hasOwnSuspense)
    {
        Node? Page(string key) => key == "a" ? "home" : hasOwnSuspense
            ? Suspense.Create(fallback: "inner", children: [Html.p(null, Data(key))])
            : Html.p(null, Data(key + "1"), Data(key + "2"));
        RenderPage(Page);
        _start(() => _setKey("b"));
        Assert.Equal(hasOwnSuspense ? "0 inner" : "pending 0 home", _host.Settle());
        _setOther(1);
        _host.Settle();
        if (hasOwnSuspense)
        {
            Assert.Equal("1 <p><b></p>", Answer("b"));
            Assert.Equal(["b"], _server.Asked);
            return;
        }
        Assert.Equal("pending 1 home", Answer("b2"));
        Assert.Equal("1 <p><b1><b2></p>", Answer("b1"));
        Assert.Equal(["b1", "b2"], _server.Asked);
        Assert.Empty(_server.Cancelled);
        _setOther(2);
        Assert.Equal("2 <p><b1><b2></p>", _host.Settle());
        _setKey("a");
        Assert.Equal("2 home", _host.Settle());
    }

    [Fact]
    public void Leaving_a_page_that_still_loads_cancels_it()
    {
        RenderPage(key => key == "a" ? "home" : Data(key));
        _start(() => _setKey("b"));
        _host.Settle();
        _start(() => _setKey("a"));
        Assert.Equal("0 home", _host.Settle());
        Assert.Equal(["b"], _server.Cancelled);
        _server.Close();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Unmounting_cancels(bool isOnPage)
    {
        RenderPage(Data);
        if (isOnPage)
        {
            Answer("a");
            _setKey("b");
            _host.Settle();
        }
        _host.Root.Unmount();
        Assert.Equal([isOnPage ? "b" : "a"], _server.Cancelled);
        _server.Close();
        Assert.Equal("", _host.Settle());
        Assert.Empty(_host.Errors);
    }

    [Fact]
    public void An_error_goes_to_the_boundary_and_a_retry_loads_again()
    {
        RenderPage(Data);
        _server.Fail("a");
        Assert.Equal("<button>no a</button>", _host.Settle());
        _host.Click("no a");
        Assert.Equal("0 loading", _host.Settle());
        Assert.Equal("0 <a>", Answer("a"));
        _start(() => _setKey("b"));
        _host.Settle();
        _server.Fail("b");
        Assert.Equal("<button>no b</button>", _host.Settle());
        Assert.Equal(["a", "a", "b"], _server.Asked);
    }

    [Fact]
    public void A_function_that_throws_at_once_counts_as_a_failed_task()
    {
        RenderPage(_ => Probe.Create(() => UseTask<string>(() => throw new FormatException("bad"), Deps.Once)));
        Assert.Equal("<button>bad</button>", _host.Settle());
    }

    [Fact]
    public void Hooks_around_it_work_as_usual()
    {
        List<string> log = [];
        Setter<int>? set = null;
        RenderPage(_ => Probe.Create(() =>
        {
            (var n, set) = UseState(0);
            UseEffect(() => { log.Add("before"); return () => log.Add("gone"); }, Deps.Once);
            var first = UseTask(ct => _server.Get("1", ct), Deps.Once);
            var second = UseTask(ct => _server.Get("2" + first, ct), [first]);
            var (last, _) = UseState("x");
            UseEffect(() => log.Add($"after {second}"), [second]);
            return $"{n}{first}{second}{last}";
        }));
        set!(5);
        Assert.Equal("0 loading", _host.Settle());
        Assert.Equal("0 loading", Answer("1"));
        Assert.Empty(log);
        Assert.Equal("0 5<1><2<1>>x", Answer("2<1>"));
        Assert.Equal(["before", "after <2<1>>"], log);
        _host.Root.Unmount();
        Assert.Equal("gone", log[^1]);
        Assert.Equal(["1", "2<1>"], _server.Asked);
    }

    [Fact]
    public void Components_next_to_each_other_load_at_the_same_time()
    {
        RenderPage(_ => Html.div(null, Data("1"), Html.p(null, Data("2"))));
        Assert.Equal(["1", "2"], _server.Asked);
        Assert.Equal("0 loading", Answer("2"));
        Assert.Equal("0 <div><1><p><2></p></div>", Answer("1"));
    }

    [Fact]
    public void A_refresh_keeps_the_old_data()
    {
        Setter<int> setVersion = null!;
        RenderPage(_ => Probe.Create(() =>
        {
            (var version, setVersion) = UseState(0);
            return UseTask(ct => _server.Get($"v{version}", ct), [version]);
        }));
        Answer("v0");
        StartTransition(() => setVersion.Update(v => v + 1));
        Assert.Equal("0 <v0>", _host.Settle());
        Assert.Equal("0 <v1>", Answer("v1"));
    }

    [Fact]
    public void Transitions_that_load_different_things_dont_wait_for_each_other()
    {
        Setter<int>[] set = new Setter<int>[2];
        Element Part(int i) => Suspense.Create(fallback: "loading", children: [Probe.Create(() =>
        {
            (var n, set[i]) = UseState(0);
            return UseTask(ct => _server.Get($"{i}{n}", ct), [n]);
        })]);
        RenderPage(_ => Fragment.Create([Part(0), Part(1)]));
        Answer("00");
        Assert.Equal("0 <00><10>", Answer("10"));
        StartTransition(() => set[0](1));
        StartTransition(() => set[1](1));
        Assert.Equal("0 <00><10>", _host.Settle());
        Assert.Equal("0 <00><11>", Answer("11"));
        Assert.Equal("0 <01><11>", Answer("01"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(7)]
    [InlineData(10)]
    public void Data_can_arrive_while_a_transition_renders(int slices)
    {
        RenderPage(key => key == "a" ? "home" : Html.div(null, Data(key), Html.p(null, "1"), Html.p(null, "2")));
        _start(() => _setKey("b"));
        _host.Root.Flush();
        for (var i = 0; i < slices; i++) _host.ContinueTransition();
        if (_server.Asked.Count == 0) _host.Settle();
        Assert.Equal("0 <div><b><p>1</p><p>2</p></div>", Answer("b"));
        Assert.Equal(["b"], _server.Asked);
    }

    [Fact]
    public void Deps_that_always_change_are_an_error_and_not_an_endless_loop()
    {
        RenderPage(_ => Probe.Create(() => UseTask(ct => _server.Get("a", ct), [new object()])));
        for (var i = 0; i < 20 && _host.Html == "0 loading"; i++) Answer("a");
        Assert.Contains("different on every render", _host.Html);
        RenderPage(_ => null);
    }

    [Fact]
    public void Quick_changes_without_a_suspense_load_nothing_twice()
    {
        _host.Render(Probe.Create(() => { (var key, _setKey) = UseState("a"); return Data(key); }));
        Assert.Equal("<a>", Answer("a"));
        foreach (var key in "bcdc")
        {
            _setKey(key.ToString());
            Assert.Equal("<a>", _host.Settle());
        }
        Assert.Equal("<c>", Answer("c"));
        Assert.Equal(["a", "b", "c", "d"], _server.Asked);
        Assert.Equal(["b", "d"], _server.Cancelled);
        _server.Close();
    }

    [Fact]
    public void Data_that_is_there_at_once_can_lead_to_other_data()
    {
        RenderPage(_ => Probe.Create(() =>
        {
            (var key, _setKey) = UseState("a");
            var data = UseTask(ct => key == "b" ? Task.FromResult("c") : _server.Get(key, ct), [key]);
            if (key == "b") _setKey(data);
            return data;
        }));
        Answer("a");
        _setKey("b");
        Assert.Equal("0 loading", _host.Settle());
        Assert.Equal("0 <c>", Answer("c"));
        Assert.Empty(_server.Cancelled);
    }

    [Fact]
    public void A_new_component_in_a_transition_can_go_from_one_load_to_another()
    {
        RenderPage(key => key == "a" ? "home" : Probe.Create(() =>
        {
            var (part, setPart) = UseState(1);
            var data = UseTask(ct => _server.Get($"{key}{part}", ct), [key, part]);
            if (part == 1) setPart(2);
            return data;
        }));
        _start(() => _setKey("b"));
        _host.Settle();
        Assert.Equal("pending 0 home", Answer("b1"));
        _start(() => _setKey("c"));
        _host.Settle();
        Assert.Equal(["b2"], _server.Cancelled);
        Assert.Equal("pending 0 home", Answer("c1"));
        Assert.Equal("0 <c2>", Answer("c2"));
        Assert.Equal(["b1", "b2", "c1", "c2"], _server.Asked);
        _server.Close();
    }

    [Fact]
    public void Unmounting_the_root_cancels_what_a_transition_loads()
    {
        RenderPage(key => key == "a" ? "home" : Data(key));
        _start(() => _setKey("b"));
        Assert.Equal("pending 0 home", _host.Settle());
        _host.Root.Unmount();
        Assert.Equal(["b"], _server.Cancelled);
        Assert.Empty(_server.Open);
        _server.Close();
    }

    [Fact]
    public void A_deferred_value_that_loads_holds_up_no_other_transition()
    {
        Setter<string> setText = null!;
        _host.Render(Probe.Create(() =>
        {
            (var text, setText) = UseState("a");
            (var other, _setOther) = UseState(0);
            var deferred = UseDeferredValue(text);
            return Fragment.Create([$"{text} {other} ", Suspense.Create(fallback: "loading", children: [Data(deferred)])]);
        }));
        Assert.Equal("a 0 <a>", Answer("a"));
        setText("b");
        Assert.Equal("b 0 <a>", _host.Settle());
        StartTransition(() => _setOther(1));
        Assert.Equal("b 1 <a>", _host.Settle());
        Assert.Equal("b 1 <b>", Answer("b"));
        // What a transition sets itself, it shows at once.
        StartTransition(() => { setText("a"); _setOther(2); });
        Assert.Equal("b 1 <b>", _host.Settle());
        Assert.Equal("a 2 <a>", Answer("a"));
        // Also when it's the value that was deferred before.
        StartTransition(() => setText("b"));
        _host.Settle();
        Assert.Equal("b 2 <b>", Answer("b"));
        Assert.Equal(["a", "b", "a", "b"], _server.Asked);
    }

    [Fact]
    public void Leaving_out_the_deps_is_an_error()
    {
        RenderPage(_ => Probe.Create(() => UseTask(() => Task.FromResult("a"), Deps.None)));
        Assert.Contains("UseTask needs deps", _host.Html);
    }

    /// <summary>However the updates, the answers and the slices mix, the page ends with the data for the last keys.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Random_updates_end_with_the_right_data_and_leave_no_load_behind(bool hasSuspense)
    {
        for (var seed = 0; seed < 500; seed++) Run(seed, hasSuspense);
    }

    private static void Run(int seed, bool hasSuspense)
    {
        var random = new Random(seed);
        var host = new FakeHost { Tick = TimeSpan.FromMilliseconds(5) };
        var server = new FakeServer();
        var set = new Setter<int>[2];
        int[] keys = [1, 1];
        Node? Load(string key) => Html.b(null, Probe.Create(() => UseTask(ct => server.Get(key, ct), [key])));
        // 0 shows nothing, 3 has a Suspense of its own, 4 loads two things, one after the other,
        // and 5 has something at once and then goes on to 1.
        Node? Content(string name, int n) => n switch
        {
            0 => null,
            3 => Html.i(null, Suspense.Create(fallback: "inner", children: [Load(name + n)])),
            4 => Probe.Create(() =>
            {
                var first = UseTask(ct => server.Get(name + "4", ct), Deps.Once);
                return UseTask(ct => server.Get(name + "5", ct), [first]) + first;
            }),
            5 => Probe.Create(() =>
            {
                var (key, setKey) = UseState("");
                var data = UseTask(ct => key == "" ? Task.FromResult(name + "1") : server.Get(key, ct), [key]);
                if (key == "") setKey(data);
                return data;
            }, key: 5),
            _ => Load(name + n),
        };
        string Expected(string name, int n) => n switch
        {
            0 => "", 3 => $"<i><b><{name}3></b></i>", 4 => $"<{name}5><{name}4>", 5 => $"<{name}1>", _ => $"<b><{name}{n}></b>",
        };
        Element Part(string name, int i) => Probe.Create(() =>
        {
            (var n, set[i]) = UseState(1);
            Node?[] content = [Content(name, n), Html.u(null)];
            return Html.p(null, hasSuspense ? Suspense.Create(fallback: "outer", children: [.. content]) : Fragment.Create([.. content]));
        });
        host.Render(Fragment.Create([Part("a", 0), Part("b", 1)]));

        for (var step = 0; step < 30; step++)
        {
            var (i, n) = (random.Next(2), random.Next(6));
            switch (random.Next(5))
            {
                case 0: set[i](keys[i] = n); break;
                case 1: StartTransition(() => set[i](keys[i] = n)); break;
                case 2: StartTransition(() => { set[i](keys[i] = n); set[1 - i](keys[1 - i] = n); }); break;
                default:
                    if (server.Open.ToList() is { Count: > 0 } open) server.Answer(open[random.Next(open.Count)]);
                    break;
            }
            if (random.Next(3) == 0) host.Root.Flush();
            for (var slice = random.Next(20); slice > 0; slice--) host.ContinueTransition();
        }

        host.Settle();
        for (var i = 0; server.Open.FirstOrDefault() is { } key; i++)
        {
            Assert.True(i < 20, $"Seed {seed} loads forever: {string.Join(" ", server.Asked)}");
            server.Answer(key);
            host.Settle();
        }
        var expected = $"<p>{Expected("a", keys[0])}<u></u></p><p>{Expected("b", keys[1])}<u></u></p>";
        Assert.True(expected == host.Html, $"Seed {seed}:\n{expected}\n{host.Html}");
        host.Root.Unmount();
        server.Close();
        Assert.Empty(host.Errors);
    }

    [Fact]
    public void Without_a_suspense_the_page_waits_and_development_warns()
    {
        Assert.Equal("", _host.Render(Html.p(null, Data("a"))));
        Assert.Contains("UseTask rendered without a <Suspense>", Assert.Single(_host.Warnings));
        Assert.Equal("<p><a></p>", Answer("a"));
    }
}
