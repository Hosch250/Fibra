namespace Fibra.Tests;

/// <summary>Transitions that wait try again when what they wait for is there, or when the page has changed where they looked. Not before.</summary>
public class TransitionWaitTests
{
    private readonly FakeHost _host = new() { Tick = TimeSpan.FromMilliseconds(5) };
    private readonly FakeServer _server = new();

    public TransitionWaitTests() => OneThread.Use();

    /// <summary>A part of a page that shows the data for its key. Starts with data that is there at once.</summary>
    private sealed class Part(FakeServer server)
    {
        public Setter<string> SetKey { get; private set; } = null!;
        public Setter<int> SetOther { get; private set; } = null!;
        public int Renders { get; private set; }

        public Element Create(bool hasSuspense = true)
        {
            var body = Probe.Create(() =>
            {
                Renders++;
                (var key, SetKey) = UseState("");
                (var other, SetOther) = UseState(0);
                var data = UseTask(ct => key == "" ? Task.FromResult("-") : server.Get(key, ct), [key]);
                return Html.p(null, data, other);
            });
            return hasSuspense ? Suspense.Create(fallback: "loading", children: [body]) : body;
        }
    }

    private Part[] RenderParts(int count)
    {
        var parts = Enumerable.Range(0, count).Select(_ => new Part(_server)).ToArray();
        _host.Render(Html.div(null, Html.Child(parts.Select(part => part.Create()))));
        for (var i = 0; i < count; i++)
        {
            var key = $"k{i}";
            StartTransition(() => parts[i].SetKey(key));
        }
        _host.Settle();
        return parts;
    }

    [Fact]
    public void Data_wakes_only_the_transition_that_waits_for_it()
    {
        var parts = RenderParts(5);
        Assert.All(parts, part => Assert.Equal(2, part.Renders));
        for (var i = 0; i < parts.Length; i++)
        {
            _server.Answer($"k{i}");
            Assert.Contains($"<k{i}>", _host.Settle());
            Assert.All(parts[..(i + 1)], part => Assert.Equal(3, part.Renders));
            Assert.All(parts[(i + 1)..], part => Assert.Equal(2, part.Renders));
        }
    }

    [Fact]
    public void An_update_somewhere_else_wakes_none()
    {
        var parts = RenderParts(3);
        parts[0].SetOther(1);
        _host.Settle();
        Assert.Equal([2, 2], parts[1..].Select(part => part.Renders));
        _server.Close();
    }

    [Fact]
    public void Data_doesnt_interrupt_the_render_of_another_transition()
    {
        var parts = RenderParts(2);
        _server.Answer("k1");
        _host.Settle();
        StartTransition(() => parts[1].SetOther(1));
        while (parts[1].Renders < 4) _host.ContinueTransition();
        _server.Answer("k0");
        Assert.Equal("<div><p><k0>0</p><p><k1>1</p></div>", _host.Settle());
        Assert.Equal(4, parts[1].Renders);
    }

    [Fact]
    public void Data_that_arrives_while_the_rest_renders_counts()
    {
        var part = new Part(_server);
        Setter<bool> setIsAsking = null!;
        _host.Render(Html.div(null, part.Create(), Probe.Create(() =>
        {
            (var isAsking, setIsAsking) = UseState(false);
            return UseTask(() => { if (isAsking) _server.Answer("a"); return Task.FromResult("b"); }, [isAsking]);
        })));
        StartTransition(() => { part.SetKey("a"); setIsAsking(true); });
        Assert.Equal("<div><p><a>0</p>b</div>", _host.Settle());
    }

    [Fact]
    public void A_waiting_component_that_goes_away_ends_its_transition()
    {
        var part = new Part(_server);
        Setter<bool> setIsOpen = null!, setIsDone = null!;
        _host.Render(Probe.Create(() =>
        {
            (var isOpen, setIsOpen) = UseState(true);
            (var isDone, setIsDone) = UseState(false);
            return Html.div(null, isDone ? "done" : "", isOpen ? part.Create() : null);
        }));
        StartTransition(() => { part.SetKey("a"); setIsDone(true); });
        _host.Settle();
        Assert.Equal("<div><p>-0</p></div>", _host.Html);
        setIsOpen(false);
        Assert.Equal("<div>done</div>", _host.Settle());
        _server.Close();
    }

    [Fact]
    public void Content_that_makes_way_for_a_fallback_doesnt_hold_up_a_transition_anymore()
    {
        var (a, b) = (new Part(_server), new Part(_server));
        _host.Render(Suspense.Create(fallback: "loading", children: [a.Create(hasSuspense: false), b.Create(hasSuspense: false)]));
        StartTransition(() => a.SetKey("a"));
        _host.Settle();
        b.SetKey("b");
        Assert.Equal("loading", _host.Settle());
        _server.Answer("b");
        // The transition is on the page now, so it hides the content like any other.
        Assert.Equal("loading", _host.Settle());
        _server.Answer("a");
        Assert.Equal("<p><a>0</p><p><b>0</p>", _host.Settle());
    }

    /// <summary>
    /// Whatever happens, no transition is forgotten: when a render of the whole tree makes them all try again, nothing changes.
    /// </summary>
    [Fact]
    public void Random_updates_and_answers_wake_all_that_can_go_on()
    {
        for (var seed = 0; seed < 600; seed++) Run(seed);
    }

    private static void Run(int seed)
    {
        var random = new Random(seed);
        var host = new FakeHost { Tick = TimeSpan.FromMilliseconds(5) };
        var server = new FakeServer();
        var page = new RandomPage(server);
        var tree = page.Create(hasPartOutside: seed % 3 == 0);
        host.Render(tree);
        for (var step = 0; step < 30; step++)
        {
            var update = page.RandomUpdate(random);
            if (random.Next(3) == 0) update();
            else StartTransition(update);
            if (random.Next(2) == 0) host.Root.Flush();
            for (var i = random.Next(20); i > 0; i--) host.ContinueTransition();
            if (random.Next(2) == 0) server.AnswerAny(random);
            if (random.Next(3) == 0) Check(step);
        }
        do Check(30);
        while (server.AnswerAny(random));
        host.Settle();
        Assert.DoesNotContain("loading", host.Html);
        Assert.False(host.HasTransition);
        host.Root.Unmount();
        server.Close();
        Assert.Empty(host.Errors);

        void Check(int step)
        {
            var before = host.Settle();
            host.Render(tree);
            Assert.True(before == host.Settle(), $"Seed {seed}, step {step}:\n{before}\n{host.Html}");
        }
    }

    /// <summary>Parts that load, alone and together, inside of each other and without a Suspense, and can go away.</summary>
    private sealed class RandomPage(FakeServer server)
    {
        private readonly Part[] _parts = [.. Enumerable.Range(0, 5).Select(_ => new Part(server))];
        private Setter<bool> _setIsOpen = null!;
        private Setter<int> _setShared = null!;
        private int _keys;

        public Element Create(bool hasPartOutside) => Probe.Create(() =>
        {
            (var shared, _setShared) = UseState(0);
            return Html.div(null, shared, Suspense.Create(fallback: "loading", children: [Closable(), _parts[2].Create(hasSuspense: false)]),
                _parts[3].Create(), _parts[4].Create(hasSuspense: !hasPartOutside));
        });

        private Element Closable() => Probe.Create(() =>
        {
            (var isOpen, _setIsOpen) = UseState(true);
            return isOpen ? Fragment.Create([_parts[0].Create(hasSuspense: false), _parts[1].Create()]) : "closed";
        });

        public Action RandomUpdate(Random random)
        {
            var part = _parts[random.Next(_parts.Length)];
            var number = random.Next(100);
            var key = $"k{_keys++}";
            return random.Next(8) switch
            {
                0 => () => _setIsOpen(number % 2 == 0),
                1 => () => _setShared(number),
                2 or 3 => () => part.SetOther(number),
                4 => () => { part.SetKey(key); _parts[number % 5].SetOther(number); },
                _ => () => part.SetKey(key),
            };
        }
    }
}
