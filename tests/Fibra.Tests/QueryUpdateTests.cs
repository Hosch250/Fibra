namespace Fibra.Tests;

/// <summary>UpdateAsync: changes that the page shows before they're saved.</summary>
public class QueryUpdateTests : QueryTestBase
{
    /// <summary>Adds a letter to the data. The save ends when the server answers "save" and the letter.</summary>
    private Task Add(string letter, string key = "a") => _query.UpdateAsync(key, old => old + letter, () => _server.Get($"save {letter}", default));

    private void Show(string key, string answer)
    {
        Show(key);
        Answer(key, answer);
        _server.Asked.Clear();
    }

    [Fact]
    public async Task Shows_the_change_everywhere_until_the_data_has_it()
    {
        Show("a", "a", "b");
        Answer("a", "1");
        Answer("b", "2");
        var update = Add("x");
        Assert.Equal("<b>1x</b><b>1x</b><b>2</b>", _host.Settle());
        Assert.False(update.IsCompleted);
        Assert.Equal("<b>1x</b><b>1x</b><b>2</b>", Answer("save x"));
        await update;
        Assert.Equal(["a", "b", "save x", "a"], _server.Asked);
        Assert.Equal("<b>1X</b><b>1X</b><b>2</b>", Answer("a", "1X"));
        Assert.Empty(_server.Open);
    }

    [Fact]
    public async Task Takes_the_change_back_when_the_save_fails()
    {
        Show("a", "1");
        var update = Add("x");
        Assert.Equal("<b>1x</b>", _host.Settle());
        _server.Fail("save x");
        Assert.Equal("no save x", (await Assert.ThrowsAsync<IOException>(() => update)).Message);
        Assert.Equal("<b>1</b>", _host.Settle());
        Assert.Equal(["save x"], _server.Asked);
        Assert.Empty(_host.Errors);
    }

    [Fact]
    public async Task A_save_that_fails_leaves_the_others()
    {
        Show("a", "1");
        var (x, y, z) = (Add("x"), Add("y"), Add("z"));
        Assert.Equal("<b>1xyz</b>", _host.Settle());
        _server.Fail("save y");
        await Assert.ThrowsAsync<IOException>(() => y);
        Assert.Equal("<b>1xz</b>", _host.Settle());
        Answer("save x");
        // The server may have z already, so nothing loads yet.
        Assert.DoesNotContain("a", _server.Open);
        Assert.Equal("<b>1xz</b>", Answer("save z"));
        Assert.Equal("<b>new</b>", Answer("a", "new"));
        await Task.WhenAll(x, z);
        Assert.Empty(_server.Open);
    }

    [Fact]
    public async Task The_last_save_failing_still_loads_what_the_others_saved()
    {
        Show("a", "1");
        var (x, y) = (Add("x"), Add("y"));
        Answer("save x");
        _server.Fail("save y");
        await Assert.ThrowsAsync<IOException>(() => y);
        Assert.Equal("<b>1x</b>", _host.Settle());
        Assert.Equal("<b>new</b>", Answer("a", "new"));
        await x;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_answer_from_a_load_during_the_save_is_not_shown(bool answersFirst)
    {
        Show("a", "1");
        _query.Invalidate("a");
        var update = Add("x");
        // It may have the change or not.
        if (answersFirst) Assert.Equal("<b>1x</b>", Answer("a", "unsure"));
        Answer("save x");
        await update;
        if (!answersFirst) Assert.Equal("<b>1x</b>", Answer("a", "unsure"));
        Assert.Equal("<b>new</b>", Answer("a", "new"));
        Assert.Empty(_server.Open);
    }

    [Fact]
    public async Task Invalidating_waits_for_the_save()
    {
        Show("a", "1");
        var update = Add("x");
        _query.Invalidate("a");
        Assert.Equal(["save x"], _server.Asked);
        _server.Fail("save x");
        await Assert.ThrowsAsync<IOException>(() => update);
        Assert.Equal("<b>new</b>", Answer("a", "new"));
        Assert.Empty(_server.Open);
    }

    [Fact]
    public async Task The_change_stays_when_the_reload_fails()
    {
        Show("a", "1");
        var update = Add("x");
        Answer("save x");
        await update;
        _server.Fail("a");
        Assert.Equal("<b>1x</b>", _host.Settle());
        Assert.Equal("no a", Assert.Single(_host.Errors).Message);
        _query.Invalidate("a");
        Assert.Equal("<b>new</b>", Answer("a", "new"));
    }

    [Fact]
    public async Task Without_data_it_only_saves()
    {
        var update = _query.UpdateAsync("a", _ => throw new InvalidOperationException(), () => _server.Get("save", default));
        Show("a");
        Answer("save");
        await update;
        // This load may have begun before the save.
        Assert.Equal(["a"], _server.Cancelled);
        Assert.Equal("loading ", Answer("a", "old"));
        Assert.Equal("<b>new</b>", Answer("a", "new"));
    }

    [Fact]
    public async Task Clearing_takes_the_change_away_and_the_save_goes_on()
    {
        Show("a", "1");
        var update = Add("x");
        Query.Clear();
        Assert.Equal("loading ", _host.Settle());
        Answer("save x");
        await update;
        Assert.Equal("loading ", Answer("a", "old"));
        Assert.Equal("<b>new</b>", Answer("a", "new"));
        _server.Close();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Data_stays_during_the_save_when_nothing_shows_it(bool succeeds)
    {
        Show("a", "1");
        var update = Add("x");
        Show("b");
        Answer("b");
        _clock.Now += TimeSpan.FromHours(1);
        _query.Preload("c");
        Assert.Equal("<b>1x</b>", Show("a"));
        if (succeeds) Answer("save x");
        else _server.Fail("save x");
        await Task.WhenAny(update);
        Assert.Equal(succeeds ? "<b>1x</b>" : "<b>1</b>", _host.Settle());
        Assert.Equal("<b>new</b>", Answer("a", "new"));
        _server.Close();
    }

    [Fact]
    public async Task A_change_that_throws_is_not_saved()
    {
        Show("a", "1");
        await Assert.ThrowsAsync<FormatException>(() => _query.UpdateAsync("a", _ => throw new FormatException(), () => _server.Get("save", default)));
        Assert.Equal("<b>1</b>", _host.Settle());
        Assert.Empty(_server.Asked);
    }

    [Fact]
    public async Task A_change_that_needs_a_failed_one_goes_with_it()
    {
        Show("a", "1");
        var x = Add("x");
        var y = _query.UpdateAsync("a", old => old.EndsWith('x') ? old + "y" : throw new FormatException(), () => _server.Get("save y", default));
        _server.Fail("save x");
        await Assert.ThrowsAsync<IOException>(() => x);
        Assert.Equal("<b>1</b>", _host.Settle());
        Assert.IsType<FormatException>(Assert.Single(_host.Errors));
        Answer("save y");
        await y;
        Assert.Equal("<b>new</b>", Answer("a", "new"));
    }

    [Fact]
    public async Task Works_for_several_queries_at_once_and_without_a_key()
    {
        var user = new Query<string>(cancel => _server.Get("user", cancel));
        _host.Render(Loading(Probe.Create(() => UseTask(async (data, _) =>
        {
            var (one, two) = (data.Get(user), data.Get(_query, "a"));
            return await one + await two;
        }, []))));
        Answer("user", "u");
        Assert.Equal("u1", Answer("a", "1"));
        var update = user.UpdateAsync(old => old + "x", () => _server.Get("save", default));
        Assert.Equal("ux1", _host.Settle());
        Answer("save");
        await update;
        Assert.Equal("new1", Answer("user", "new"));
    }

    [Fact]
    public async Task A_save_function_without_a_task_is_an_error()
    {
        Show("a", "1");
        await Assert.ThrowsAsync<InvalidOperationException>(() => _query.UpdateAsync("a", old => old + "x", () => null!));
        Assert.Equal("<b>1</b>", _host.Settle());
    }

    /// <summary>Whatever the order, no change is there twice or gets lost, and the page ends with the server's data.</summary>
    [Fact]
    public void Random_saves_and_loads_never_show_a_change_twice_or_lose_one()
    {
        for (var seed = 0; seed < 2000; seed++) Run(seed);
    }

    private static void Run(int seed)
    {
        var random = new Random(seed);
        Cache.Value = new(new Clock());
        var host = new FakeHost { Tick = TimeSpan.FromMilliseconds(5) };
        var stored = "";
        var saved = "";
        var failed = "";
        // Added before there was any data. They show up with a later load.
        var early = "";
        List<Action> steps = [];
        List<Task> updates = [];
        // The server reads and stores at some moment between the question and the answer.
        Task<string> Load()
        {
            var answer = new TaskCompletionSource<string>();
            steps.Add(() => { var value = stored; steps.Add(() => answer.SetResult(value)); });
            return answer.Task;
        }
        Task Save(char letter, bool fails)
        {
            var answer = new TaskCompletionSource();
            steps.Add(() =>
            {
                if (!fails) stored += letter;
                steps.Add(() =>
                {
                    if (fails) { failed += letter; answer.SetException(new IOException()); }
                    else { saved += letter; answer.SetResult(); }
                });
            });
            return answer.Task;
        }
        void Step()
        {
            var step = steps[random.Next(steps.Count)];
            steps.Remove(step);
            step();
        }
        void Check()
        {
            var shown = host.Settle();
            if (shown == "loading ") return;
            Assert.True(shown.Distinct().Count() == shown.Length, $"Seed {seed} shows a change twice: {shown}");
            Assert.True(saved.Except(early).All(shown.Contains), $"Seed {seed} shows {shown} without all of {saved}");
            Assert.False(failed.Any(shown.Contains), $"Seed {seed} shows {shown} with some of {failed}");
        }

        var query = new Query<string>(Load);
        host.Render(Loading(Probe.Create(() => UseTask(query))));
        host.Settle();
        for (var letter = 'a'; letter <= 'h';)
        {
            switch (random.Next(5))
            {
                case 0 or 1:
                    var added = letter++;
                    if (host.Html == "loading ") early += added;
                    updates.Add(query.UpdateAsync(old => old + added, () => Save(added, random.Next(3) == 0)));
                    break;
                case 2 when random.Next(3) == 0: query.Invalidate(); break;
                case var _ when steps.Count > 0: Step(); break;
            }
            Check();
        }
        while (steps.Count > 0)
        {
            Step();
            Check();
        }
        Assert.All(updates, update => Assert.True(update.IsCompleted));
        Assert.True(stored == host.Settle(), $"Seed {seed} ends with {host.Html} instead of {stored}");
        Assert.Empty(host.Errors);
    }
}
