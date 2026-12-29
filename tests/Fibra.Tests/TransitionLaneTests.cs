namespace Fibra.Tests;

/// <summary>Transitions that finish separately, and those that have to finish together.</summary>
public class TransitionLaneTests
{
    /// <summary>Stops after every fiber, so that a test can do something in between.</summary>
    private readonly FakeHost _host = new() { Tick = TimeSpan.FromMilliseconds(5) };
    private readonly LazyCode _code = new();

    public TransitionLaneTests() => OneThread.Use();

    /// <summary>For a test that ends before the code is there: xUnit waits for everything that it has started.</summary>
    private void EndLoading() => _code.Loading.SetResult();

    /// <summary>One of two parts of a page. Shows "name:value", and waits for code from 5 on.</summary>
    private sealed class Part(string name, LazyCode code)
    {
        public Setter<int> Set { get; private set; } = null!;
        public TransitionStarter Start { get; private set; } = null!;
        public int Renders { get; private set; }

        public Element Create() => Probe.Create(() =>
        {
            Renders++;
            (var value, Set) = UseState(0);
            (var isPending, Start) = UseTransition();
            return Html.p(null, isPending ? "pending " : "", Suspense.Create(fallback: "loading",
                children: [value < 5 ? $"{name}:{value}" : code.Create(() => $"{name}:{value}")]));
        });
    }

    private (Part A, Part B) RenderParts()
    {
        var (a, b) = (new Part("a", _code), new Part("b", _code));
        _host.Render(Fragment.Create([a.Create(), b.Create()]));
        return (a, b);
    }

    [Fact]
    public void One_that_waits_for_code_holds_up_no_other()
    {
        var (a, b) = RenderParts();
        a.Start(() => a.Set(5));
        b.Start(() => b.Set(1));
        Assert.Equal("<p>pending a:0</p><p>b:1</p>", _host.Settle());
        b.Start(() => b.Set(2));
        Assert.Equal("<p>pending a:0</p><p>b:2</p>", _host.Settle());
        Assert.False(_host.HasTransition);
        _code.Loading.SetResult();
        Assert.Equal("<p>a:5</p><p>b:2</p>", _host.Settle());
        Assert.Equal(1, _code.Loads);
    }

    [Fact]
    public void Those_that_set_the_same_state_finish_together()
    {
        var (a, b) = RenderParts();
        a.Start(() => a.Set(5));
        _host.Settle();
        b.Start(() => { b.Set(1); a.Set.Update(n => n + 1); });
        Assert.Equal("<p>pending a:0</p><p>pending b:0</p>", _host.Settle());
        _code.Loading.SetResult();
        Assert.Equal("<p>a:6</p><p>b:1</p>", _host.Settle());
    }

    [Fact]
    public void Setting_a_state_to_what_another_transition_set_counts_too()
    {
        var (a, b) = RenderParts();
        a.Start(() => a.Set(5));
        b.Start(() => { b.Set(1); a.Set(5); });
        Assert.Equal("<p>pending a:0</p><p>pending b:0</p>", _host.Settle());
        _code.Loading.SetResult();
        Assert.Equal("<p>a:5</p><p>b:1</p>", _host.Settle());
    }

    [Fact]
    public void Those_of_one_UseTransition_finish_together()
    {
        var (a, b) = RenderParts();
        a.Start(() => a.Set(5));
        _host.Settle();
        a.Start(() => b.Set(1));
        Assert.Equal("<p>pending a:0</p><p>b:0</p>", _host.Settle());
        _code.Loading.SetResult();
        Assert.Equal("<p>a:5</p><p>b:1</p>", _host.Settle());
    }

    [Fact]
    public void Those_that_were_together_are_separate_again_afterwards()
    {
        var (a, b) = RenderParts();
        StartTransition(() => { a.Set(1); b.Set(1); });
        Assert.Equal("<p>a:1</p><p>b:1</p>", _host.Settle());
        a.Start(() => a.Set(5));
        b.Start(() => b.Set(2));
        Assert.Equal("<p>pending a:1</p><p>b:2</p>", _host.Settle());
        EndLoading();
    }

    [Fact]
    public void A_new_one_doesnt_interrupt_the_one_that_renders()
    {
        var (a, b) = RenderParts();
        StartTransition(() => a.Set(1));
        while (a.Renders < 2) _host.ContinueTransition();
        StartTransition(() => b.Set(1));
        Assert.Equal("<p>a:1</p><p>b:1</p>", _host.Settle());
        Assert.Equal(2, a.Renders);
    }

    [Fact]
    public void Urgent_updates_dont_show_what_transitions_set()
    {
        var (a, b) = RenderParts();
        StartTransition(() => a.Set(5));
        StartTransition(() => b.Set.Update(n => n + 1));
        b.Set.Update(n => n + 2);
        _host.Root.Flush();
        Assert.Equal("<p>a:0</p><p>b:2</p>", _host.Html);
        Assert.Equal("<p>a:0</p><p>b:3</p>", _host.Settle());
        EndLoading();
    }

    [Fact]
    public async Task An_async_one_shows_its_steps_while_another_waits()
    {
        var (a, b) = RenderParts();
        a.Start(() => a.Set(5));
        TaskCompletionSource wait = new(), done = new();
        b.Start.Async(async () => { b.Set(1); await wait.Task; b.Set(2); done.SetResult(); });
        Assert.Equal("<p>pending a:0</p><p>pending b:1</p>", _host.Settle());
        wait.SetResult();
        await done.Task;
        Assert.Equal("<p>pending a:0</p><p>b:2</p>", _host.Settle());
        EndLoading();
    }

    [Fact]
    public void A_render_that_sets_what_another_transition_has_set_starts_over_with_both()
    {
        Setter<int> setValue = null!, setCopy = null!;
        List<string> pages = [];
        _host.Render(Probe.Create(() =>
        {
            (var value, setValue) = UseState(0);
            (var copy, setCopy) = UseState(0);
            var (last, setLast) = UseState(0);
            if (value != last) { setLast(value); setCopy.Update(c => c + 10); }
            return Html.p(null, $"{value} {copy}");
        }));
        StartTransition(() => setValue(1));
        StartTransition(() => setCopy(5));
        for (var i = 0; i < 50; i++)
        {
            _host.ContinueTransition();
            if (pages.LastOrDefault() != _host.Html) pages.Add(_host.Html);
        }
        Assert.Equal(["<p>0 0</p>", "<p>1 15</p>"], pages);
    }

    [Fact]
    public async Task Those_that_set_a_removed_component_end_too()
    {
        TaskCompletionSource[] answers = [new(), new()];
        Setter<int> setTotal = null!;
        Setter<bool> setIsOpen = null!;
        Func<int, Task> save = null!;
        var dialog = Probe.Create(() =>
        {
            (_, save, _) = UseActionState<int, int>(async (_, i) => { await answers[i].Task; setTotal(i + 1); return i + 1; }, 0);
            return "dialog";
        });
        _host.Render(Probe.Create(() =>
        {
            (var total, setTotal) = UseState(0);
            (var isOpen, setIsOpen) = UseState(true);
            return Html.p(null, total, isOpen ? dialog : null);
        }));
        var saves = Task.WhenAll(save(0), save(1));
        setIsOpen(false);
        Assert.Equal("<p>0</p>", _host.Settle());
        foreach (var answer in answers)
        {
            answer.SetResult();
            _host.Settle();
        }
        await saves;
        Assert.Equal("<p>2</p>", _host.Settle());
        Assert.False(_host.HasTransition);
    }

    [Fact]
    public void Unmounting_ends_those_that_wait()
    {
        var (a, _) = RenderParts();
        a.Start(() => a.Set(5));
        _host.Settle();
        _host.Render("empty");
        Assert.Equal("empty", _host.Settle());
        Assert.False(_host.HasTransition);
        EndLoading();
    }
}
