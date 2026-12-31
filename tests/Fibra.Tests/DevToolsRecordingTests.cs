using System.Text.Json;
using Fibra.Tests.Components;

namespace Fibra.Tests;

/// <summary>What DevTools records, and what it highlights (spec 7.1).</summary>
public class DevToolsRecordingTests
{
    private readonly FakeHost _host = new();
    private Recording _recording = new();

    public DevToolsRecordingTests()
    {
        OneThread.Use();
        _host.Root.Inspector = new(() => { }) { Recording = _recording };
    }

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement;

    /// <summary>Such as "2 Click in &lt;Label&gt; (1)", with the number of renders.</summary>
    private string[] Updates(int after = 0) => [.. Parse(RecordingJson.Updates(_recording, after)).GetProperty("updates").EnumerateArray()
        .Select(update => $"{update.GetProperty("number")} {update.GetProperty("trigger").GetString()} ({update.GetProperty("count")})")];

    /// <summary>Such as "Label: Prop name changed."</summary>
    private string[] Renders(int update) => [.. Parse(_host.Root.DescribeRenders(_recording.Find(update)!)).EnumerateArray().Select(render =>
        $"{render.GetProperty("name").GetString()}: {string.Join(" ", render.GetProperty("changes").EnumerateArray().Select(change => change.GetProperty("text").GetString()))}"
        + (render.TryGetProperty("isGone", out _) ? " Gone." : ""))];

    [Fact]
    public void Each_update_has_what_asked_for_it_and_what_rendered()
    {
        _host.Render(InspectedApp.Create());
        _host.Click("name");
        _host.Click("tint");
        Assert.Equal(["1 First render (5)", "2 Click in <InspectedApp> (4)", "3 Click in <InspectedApp> (5)"], Updates());
        Assert.Equal(["3 Click in <InspectedApp> (5)"], Updates(after: 2));
        Assert.Empty(Updates(after: 3));
        // Later updates don't change what is told about it.
        Assert.Equal([
            "InspectedApp: State name changed.",
            "Label: Prop name changed.",
            "Clicker: Prop onClick is a new function.",
            "Counters: <InspectedApp> above it rendered. Its own props are equal.",
        ], Renders(2));
        Assert.True(_recording.Find(1)!.Time > TimeSpan.Zero);
    }

    [Fact]
    public void Updates_outside_of_events_are_told_apart()
    {
        Setter<int> set = null!;
        var effect = false;
        Element App() => Probe.Create(() =>
        {
            (var count, set) = UseState(0);
            UseEffect(() => { if (effect) set(10); }, [count]);
            return null;
        });
        _host.Render(App());
        _host.Settle();
        effect = true;
        set(1);
        _host.Settle();
        _host.Render(App());
        Assert.Equal(["1 First render (1)", "2 State of <Probe> was set (1)", "3 An effect set state of <Probe> (1)", "4 The app called Render (1)"], Updates());
    }

    [Fact]
    public void Data_that_arrives_asks_for_an_update()
    {
        var data = new TaskCompletionSource<int>();
        _host.Render(Suspense.Create("wait", [Loaded.Create(() => data.Task)]));
        data.SetResult(42);
        _host.Settle();
        Assert.Equal(["1 First render (1)", "2 Data arrived for <Loaded> (1)"], Updates());
    }

    [Fact]
    public void A_transition_keeps_its_cause_when_it_starts_over()
    {
        Setter<int> setSlow = null!, setFast = null!;
        _host.Render(Probe.Create(() =>
        {
            (var slow, setSlow) = UseState(0);
            (var fast, setFast) = UseState(0);
            return Html.div(new() { onClick = Html.onClick.Of(() => StartTransition(() => setSlow(1))) }, Label.Create($"{slow}"), Label.Create($"{fast}"), Label.Create("x"));
        }));
        _host.Tick = TimeSpan.FromMilliseconds(5);
        _host.Dispatch(_host.Find("div"), "click");
        _host.ContinueTransition();
        _host.ContinueTransition();
        setFast(1); // which throws the transition's render away
        _host.Settle();
        Assert.Equal(["1 First render (4)", "2 State of <Probe> was set (4)", "3 Click in <Probe> (transition) (4)"], Updates());
        Assert.Equal(["Probe: State UseState changed.", "Label: Prop name changed."], Renders(3)[..2]);
    }

    [Fact]
    public void Components_that_are_gone_are_still_listed()
    {
        _host.Render(Label.Create("a"));
        _host.Render(null);
        Assert.Equal(["Label: It's new on the page. Gone."], Renders(1));
        Assert.Equal(["1 First render (1)"], Updates());
    }

    [Fact]
    public void A_key_tells_the_rows_of_a_list_apart()
    {
        _host.Render(Html.ul(null, Probe.Create(() =>
        {
            var (count, setCount) = UseState(0);
            return Html.button(new() { onClick = Html.onClick.Of(() => setCount(count + 1)) }, "more");
        }, key: 7)));
        _host.Click("more");
        Assert.Equal("2 Click in <Probe key=7> (1)", Updates()[1]);
    }

    [Fact]
    public void The_oldest_updates_are_forgotten()
    {
        void Use(Recording recording) => _host.Root.Inspector!.Recording = _recording = recording;
        void RenderTimes(int count, Func<Node> create) { for (var i = 0; i < count; i++) _host.Render(create()); }

        Use(new(maxUpdates: 3));
        RenderTimes(5, () => Label.Create("a"));
        Assert.Equal((3, 3), (_recording.First, Updates().Length));
        Assert.Null(_recording.Find(2));

        Use(new(maxRenders: 5));
        RenderTimes(4, () => Html.div(null, Label.Create("a"), Label.Create("b")));
        Assert.Equal((3, 2), (_recording.First, Updates().Length));

        Use(new(maxRenders: 1));
        RenderTimes(2, () => Html.div(null, Label.Create("a"), Label.Create("b")));
        Assert.Single(Updates());
    }

    [Fact]
    public void Nothing_is_kept_without_a_recording()
    {
        _host.Root.Inspector!.Recording = null;
        _host.Render(Label.Create("a"));
        Assert.Empty(Updates());
        Assert.Null(_host.Root.Inspector.Triggers);
        Assert.Equal("", _host.Root.DescribeHighlights());
    }

    [Fact]
    public void Highlights_are_what_rendered_since_the_last_time()
    {
        string[] Take() => [.. Parse(_host.Root.DescribeHighlights()).EnumerateArray()
            .Select(item => $"{item.GetProperty("name").GetString()} {item.GetProperty("count")} {item.GetProperty("nodes").GetArrayLength()}")];

        _host.Render(InspectedApp.Create());
        _host.Root.Inspector!.Highlights = new();
        _host.Click("name");
        _host.Click("other");
        Assert.Equal(["InspectedApp 2 7", "Label 2 1", "Clicker 2 1", "Counters 2 1"], Take());
        Assert.Empty(Take());
    }
}
