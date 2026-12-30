namespace Fibra.Tests;

/// <summary>Data that components share, through UseTask with a Query.</summary>
public class QueryTests
{
    private static readonly AsyncLocal<QueryCache?> Cache = new();
    static QueryTests() => QueryCache.Finder = () => Cache.Value;

    private readonly FakeHost _host = new() { Tick = TimeSpan.FromMilliseconds(5) };
    private readonly FakeServer _server = new();
    private readonly Clock _clock = new();
    private readonly Query<string, string> _query;
    private readonly QueryCache _cache;

    private sealed class Clock : TimeProvider
    {
        public TimeSpan Now { get; set; } = TimeSpan.FromHours(1);
        public override long GetTimestamp() => Now.Ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    }

    public QueryTests()
    {
        OneThread.Use();
        Cache.Value = _cache = new(_clock);
        _query = new(_server.Get);
    }

    private Element Data(string key) => Probe.Create(() => Html.b(null, UseTask(_query, key)));
    private static Element Loading(params Node?[] children) => Suspense.Create(fallback: "loading ", children: [.. children]);

    private string Answer(string key, string? value = null)
    {
        _server.Answer(key, value);
        return _host.Settle();
    }

    /// <summary>Shows the data for these keys, each in a Suspense of its own.</summary>
    private string Show(params string[] keys)
    {
        _host.Render(Fragment.Create([.. keys.Select((key, i) => Fragment.Create([Loading(Data(key))], key: i))]));
        return _host.Settle();
    }

    [Fact]
    public void Components_with_the_same_key_share_one_request()
    {
        Assert.Equal("loading loading loading ", Show("a", "a", "b"));
        Assert.Equal(["a", "b"], _server.Asked);
        Assert.Equal("<b><a></b><b><a></b>loading ", Answer("a"));
        Assert.Equal("<b><a></b><b><a></b><b><b></b>", Answer("b"));
        Show("a", "a", "b", "a");
        Assert.Equal(["a", "b"], _server.Asked);
    }

    [Fact]
    public void Invalidating_loads_again_and_keeps_the_old_data_meanwhile()
    {
        Show("a", "a", "b");
        Answer("a");
        Answer("b");
        _query.Invalidate("a");
        Assert.Equal("<b><a></b><b><a></b><b><b></b>", _host.Settle());
        Assert.Equal(["a", "b", "a"], _server.Asked);
        Assert.Equal("<b>new</b><b>new</b><b><b></b>", Answer("a", "new"));
        _query.Invalidate();
        Assert.Equal(["a", "b", "a", "a", "b"], _server.Asked);
        Answer("a", "newer");
        Assert.Equal("<b>newer</b><b>newer</b><b>new b</b>", Answer("b", "new b"));
        _query.Invalidate("unknown");
        Assert.Equal(5, _server.Asked.Count);
    }

    [Fact]
    public void Invalidating_during_a_load_takes_only_the_later_answer()
    {
        Show("a");
        _query.Invalidate("a");
        Assert.Equal(["a"], _server.Cancelled);
        Assert.Equal("loading ", Answer("a", "old"));
        Assert.Equal("<b>new</b>", Answer("a", "new"));
        _query.Invalidate("a");
        _query.Invalidate("a");
        Assert.Equal("<b>new</b>", Answer("a", "older"));
        Assert.Equal("<b>newest</b>", Answer("a", "newest"));
    }

    [Fact]
    public void Data_that_comes_back_shows_at_once_and_loads_again()
    {
        Show("a");
        Answer("a");
        Show("b");
        Answer("b");
        Assert.Equal("<b><a></b>", Show("a"));
        Assert.Equal(["a", "b"], _server.Asked);

        Show("b");
        _clock.Now += TimeSpan.FromMinutes(4);
        Assert.Equal("<b><a></b>", Show("a"));
        Assert.Equal(["a", "b", "a"], _server.Asked);
        Assert.Equal("<b>new</b>", Answer("a", "new"));
    }

    [Fact]
    public void Data_that_nothing_shows_is_forgotten_after_a_while()
    {
        Show("a", "c");
        Answer("a");
        Answer("c");
        Show("c");
        _clock.Now += TimeSpan.FromMinutes(6);
        Show("c", "b");
        Assert.Equal(2, _cache.Count);
        Answer("b");
        Assert.Equal("loading ", Show("a"));
        Answer("a");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Invalidated_data_that_nothing_shows_is_never_shown(bool all)
    {
        Show("a");
        Answer("a");
        Show();
        if (all) _query.Invalidate();
        else _query.Invalidate("a");
        Assert.Equal(["a"], _server.Asked);
        Assert.Equal("loading ", Show("a"));
        Assert.Equal("<b>new</b>", Answer("a", "new"));
    }

    [Fact]
    public void Preloaded_data_needs_no_fallback()
    {
        _query.Preload("a");
        _query.Preload("a");
        _server.Answer("a");
        _query.Preload("a");
        Assert.Equal("<b><a></b>", Show("a"));
        Assert.Equal(["a"], _server.Asked);
    }

    [Fact]
    public void A_preload_goes_on_when_the_component_that_waits_goes_away()
    {
        _query.Preload("a");
        Show("a");
        Show();
        Assert.Empty(_server.Cancelled);
        _server.Answer("a");
        Assert.Equal("<b><a></b>", Show("a"));
    }

    [Fact]
    public void A_load_ends_with_the_last_component_that_waits()
    {
        Show("a", "a");
        Show("a");
        Assert.Empty(_server.Cancelled);
        Show("b");
        Assert.Equal(["a"], _server.Cancelled);
        Show("a", "b");
        Assert.Equal(["a", "b", "a"], _server.Asked);
        Answer("a", "too late");
        Answer("a");
        Assert.Equal("<b><a></b><b><b></b>", Answer("b"));
    }

    [Fact]
    public void An_error_goes_to_the_boundaries_and_a_retry_loads_again()
    {
        Node? Page(object key) => ErrorBoundary.Create(
            (error, reset) => Html.button(new() { onClick = Html.onClick.Of(reset) }, error.Message), _ => { }, children: [Loading(Data("a"))], key: key);
        _host.Render(Fragment.Create([Page(1), Page(2)]));
        _server.Fail("a");
        Assert.Equal("<button>no a</button><button>no a</button>", _host.Settle());
        Assert.Equal(["a"], _server.Asked);
        _host.Dispatch(_host.All("button").First(), "click");
        Assert.Equal("loading <button>no a</button>", _host.Settle());
        _host.Dispatch(_host.All("button").First(), "click");
        Assert.Equal("loading loading ", _host.Settle());
        Assert.Equal(["a", "a"], _server.Asked);
        Assert.Equal("<b><a></b><b><a></b>", Answer("a"));
        Assert.Empty(_host.Errors);
    }

    [Fact]
    public void A_failed_reload_keeps_the_old_data_and_is_reported_once()
    {
        Show("a", "a");
        Answer("a");
        _query.Invalidate("a");
        _server.Fail("a");
        Assert.Equal("<b><a></b><b><a></b>", _host.Settle());
        Assert.Equal("no a", Assert.Single(_host.Errors).Message);
        _query.Invalidate("a");
        Assert.Equal("<b>new</b><b>new</b>", Answer("a", "new"));
    }

    [Fact]
    public void A_failed_preload_is_tried_again_when_a_component_needs_it()
    {
        _query.Preload("a");
        _server.Fail("a");
        Assert.Equal("loading ", Show("a"));
        Assert.Equal("<b><a></b>", Answer("a"));
        Assert.Empty(_host.Errors);
    }

    [Fact]
    public void A_transition_keeps_the_old_data_until_the_new_is_there()
    {
        Setter<string> setKey = null!;
        _host.Render(Probe.Create(() =>
        {
            (var key, setKey) = UseState("a");
            return Loading(Data(key));
        }));
        Answer("a");
        StartTransition(() => setKey("b"));
        Assert.Equal("<b><a></b>", _host.Settle());
        StartTransition(() => setKey("c"));
        Assert.Equal("<b><a></b>", _host.Settle());
        Assert.Equal(["b"], _server.Cancelled);
        Assert.Equal("<b><c></b>", Answer("c"));
        // The old key is known.
        setKey("a");
        Assert.Equal("<b><a></b>", _host.Settle());
        _query.Invalidate("c");
        Assert.Equal(["a", "b", "c"], _server.Asked);
        _server.Close();
    }

    [Fact]
    public void A_new_component_in_a_transition_loads_once()
    {
        Setter<bool> setIsOpen = null!;
        _host.Render(Probe.Create(() =>
        {
            (var isOpen, setIsOpen) = UseState(false);
            return Loading(isOpen ? Data("a") : "closed");
        }));
        StartTransition(() => setIsOpen(true));
        Assert.Equal("closed", _host.Settle());
        Assert.Equal("<b><a></b>", Answer("a"));
        Assert.Equal(["a"], _server.Asked);
        _query.Invalidate("a");
        Assert.Equal("<b>new</b>", Answer("a", "new"));
    }

    [Fact]
    public void Data_can_change_while_a_transition_renders_with_it()
    {
        for (var slices = 1; slices < 12; slices++)
        {
            _host.Render(null);
            Setter<bool> setIsOpen = null!;
            _host.Render(Fragment.Create([Loading(Data("a")), Probe.Create(() =>
            {
                (var isOpen, setIsOpen) = UseState(false);
                return isOpen ? Loading(Data("a")) : null;
            })]));
            _host.Settle();
            if (slices == 1) Answer("a");
            StartTransition(() => setIsOpen(true));
            for (var i = 0; i < slices; i++) _host.ContinueTransition();
            _query.Invalidate("a");
            Assert.Equal($"<b>{slices}</b><b>{slices}</b>", Answer("a", $"{slices}"));
        }
    }

    [Fact]
    public void Data_that_expires_while_a_transition_renders_with_it_can_still_be_invalidated()
    {
        _query.Preload("a");
        _server.Answer("a");
        Setter<bool> setIsOpen = null!;
        var hasRendered = false;
        _host.Render(Probe.Create(() =>
        {
            (var isOpen, setIsOpen) = UseState(false);
            return isOpen ? Loading(Probe.Create(() => { var data = UseTask(_query, "a"); hasRendered = true; return Html.b(null, data); })) : null;
        }));
        StartTransition(() => setIsOpen(true));
        while (!hasRendered) _host.ContinueTransition();
        _clock.Now += TimeSpan.FromHours(1);
        _query.Preload("b");
        Assert.Equal("<b><a></b>", _host.Settle());
        // It's old, so it loads again by itself.
        Assert.Equal("<b>newer</b>", Answer("a", "newer"));
        _query.Invalidate("a");
        Assert.Equal("<b>new</b>", Answer("a", "new"));
        _server.Close();
    }

    [Fact]
    public void Data_kept_for_no_time_still_reaches_the_page()
    {
        var query = new Query<string, string>(_server.Get) { KeepFor = TimeSpan.Zero };
        _host.Render(Loading(Probe.Create(() => UseTask(query, "a"))));
        _clock.Now += TimeSpan.FromSeconds(30);
        Assert.Equal("<a>", Answer("a"));
        Assert.Equal(["a"], _server.Asked);
    }

    [Fact]
    public void Keys_are_compared_by_value_and_queries_are_separate()
    {
        var pages = new Query<(int Customer, int Page), string>((key, cancel) => _server.Get($"{key.Customer}/{key.Page}", cancel));
        var names = new Query<(int, int), string>(key => Task.FromResult($"{key}"));
        var user = new Query<string>(cancel => _server.Get("user", cancel));
        _host.Render(Loading(Probe.Create(() => UseTask(pages, (1, 2))), Probe.Create(() => UseTask(pages, (1, 2))),
            Probe.Create(() => UseTask(names, (1, 2))), Probe.Create(() => UseTask(user)), Probe.Create(() => UseTask(user))));
        Answer("1/2");
        Assert.Equal("<1/2><1/2>(1, 2)<user><user>", Answer("user"));
        Assert.Equal(["1/2", "user"], _server.Asked);
        user.Invalidate();
        Assert.Equal("<1/2><1/2>(1, 2)newnew", Answer("user", "new"));
        user.Preload();
        Assert.Equal(3, _server.Asked.Count);
    }

    /// <summary>Whatever happens, all that show a key end with the last answer for it, and nothing goes on loading.</summary>
    [Fact]
    public void Random_updates_end_with_the_latest_data_everywhere()
    {
        for (var seed = 0; seed < 500; seed++) Run(seed);
    }

    private static void Run(int seed)
    {
        var random = new Random(seed);
        var clock = new Clock();
        var cache = Cache.Value = new(clock);
        var host = new FakeHost { Tick = TimeSpan.FromMilliseconds(5) };
        var server = new FakeServer();
        var version = 0;
        // The data on the server, which only changes together with an Invalidate.
        var latest = new Dictionary<string, string> { ["a"] = "a0", ["b"] = "b0", ["c"] = "c0" };
        var query = new Query<string, string>(async (key, cancel) => { var value = latest[key]; await server.Get(key, cancel); return value; });
        var set = new Setter<string>[4];
        string[] shown = ["a", "a", "b", ""];
        host.Render(Fragment.Create([.. Enumerable.Range(0, 4).Select(i => Probe.Create(() =>
        {
            (var key, set[i]) = UseState(shown[i]);
            var data = key == "" ? null : Probe.Create(() => UseTask(query, key));
            return Html.p(null, i % 2 == 0 ? Loading(data) : Loading(Html.i(null, data)));
        }, key: i))]));

        for (var step = 0; step < 40; step++)
        {
            var key = "abc"[random.Next(3)].ToString();
            switch (random.Next(8))
            {
                case 0 or 1:
                    var i = random.Next(4);
                    var to = random.Next(4) == 0 ? "" : key;
                    shown[i] = to;
                    if (random.Next(2) == 0) set[i](to);
                    else StartTransition(() => set[i](to));
                    break;
                case 2: latest[key] = $"{key}{++version}"; query.Invalidate(key); break;
                case 3: query.Preload(key); break;
                case 4: clock.Now += TimeSpan.FromSeconds(random.Next(200)); break;
                default: server.AnswerAny(random); break;
            }
            if (random.Next(3) == 0) host.Root.Flush();
            for (var slice = random.Next(15); slice > 0; slice--) host.ContinueTransition();
        }
        host.Settle();
        for (var i = 0; server.AnswerAny(random); i++)
        {
            Assert.True(i < 30, $"Seed {seed} loads forever.");
            host.Settle();
        }
        var expected = string.Concat(shown.Select((key, i) => (key == "" ? "" : latest[key]) is var data && i % 2 == 0 ? $"<p>{data}</p>" : $"<p><i>{data}</i></p>"));
        Assert.True(expected == host.Settle(), $"Seed {seed}:\n{expected}\n{host.Html}");
        host.Root.Unmount();
        server.Close();
        Assert.Empty(host.Errors);
        clock.Now += TimeSpan.FromHours(1);
        _ = query.EntryOf("other");
        Assert.Equal(1, cache.Count);
        server.Close();
    }
}
