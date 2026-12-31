using System.Text.Json;
using Fibra.Tests.Components;

namespace Fibra.Tests;

/// <summary>What DevTools tells about the components (spec 7.1). The panel itself is tested in tests/browser.</summary>
public class DevToolsTests
{
    private readonly FakeHost _host = new();
    private int _updates;

    public DevToolsTests()
    {
        OneThread.Use();
        _host.Root.Inspector = new(() => _updates++);
    }

    private JsonElement[] Tree => [.. JsonDocument.Parse(_host.Root.DescribeTree()).RootElement.EnumerateArray()];
    private int IdOf(string name) => Tree.First(item => item.GetProperty("name").GetString() == name).GetProperty("id").GetInt32();
    private JsonElement Details(string name) => JsonDocument.Parse(_host.Root.DescribeDetails(IdOf(name))).RootElement;

    /// <summary>Such as "count = 1 (UseState)".</summary>
    private string[] Values(string name, string list) => [.. Details(name).GetProperty(list).EnumerateArray().Select(item =>
        $"{item.GetProperty("name").GetString()} = {item.GetProperty("value").GetProperty("text").GetString()} ({item.GetProperty("note").GetString()})")];

    private string Cause(string name)
    {
        var details = Details(name);
        var changes = details.GetProperty("changes").EnumerateArray().Select(change => change.TryGetProperty("before", out var before)
            ? $"{change.GetProperty("text").GetString()} {before.GetProperty("text").GetString()} > {change.GetProperty("after").GetProperty("text").GetString()}"
            : change.GetProperty("text").GetString());
        return string.Join(" ", changes) + (details.GetProperty("isUnneeded").GetBoolean() ? " Unneeded." : "");
    }

    [Fact]
    public void The_tree_has_the_components_and_not_the_elements()
    {
        _host.Render(InspectedApp.Create());
        Assert.Equal(["0 InspectedApp", "1 Tint", "2 Label", "2 Kept", "2 Clicker", "2 Counters"],
            Tree.Select(item => $"{item.GetProperty("depth")} {item.GetProperty("name")}"));
        Assert.Equal(1, _updates);
    }

    [Fact]
    public void Hooks_have_the_names_from_the_code()
    {
        _host.Render(InspectedApp.Create());
        Assert.Equal(["name = \"a; (b\" (UseState)", "tint = \"red\" (UseState)", " = 0 (UseState)"], Values("InspectedApp", "hooks"));
        Assert.Equal(["start = 5 ()"], Values("Counters", "props"));
        Assert.Equal(["Tint = \"red\" ()"], Values("Kept", "contexts"));
    }

    [Fact]
    public void What_a_custom_hook_keeps_is_shown_as_a_part_of_it()
    {
        _host.Render(Counters.Create(5));
        var hooks = Values("Counters", "hooks");
        Assert.StartsWith("id = \"fibra-", hooks[0]);
        Assert.Equal(["count = 5 (UseCounter › UseState)", "count = true (UseCounter › UseRef)", "twice = 10 (UseMemo)"], hooks[1..]);
    }

    [Fact]
    public void Components_from_csxm_files_have_a_place()
    {
        _host.Render(InspectedApp.Create());
        var place = Details("Label").GetProperty("place");
        var path = place.GetProperty("path").GetString()!;
        Assert.EndsWith("Inspected.csxm", path);
        Assert.Contains(" Label(", System.IO.File.ReadLines(path).ElementAt(place.GetProperty("line").GetInt32() - 1));
        Assert.False(Details("Tint").TryGetProperty("place", out _));
    }

    [Fact]
    public void Each_render_has_its_cause()
    {
        _host.Render(InspectedApp.Create());
        Assert.Equal("It's new on the page.", Cause("Label"));

        _host.Click("name");
        Assert.Equal("State name changed. \"a; (b\" > \"next\"", Cause("InspectedApp"));
        Assert.Equal("Prop name changed. \"a; (b\" > \"next\"", Cause("Label"));
        Assert.Equal("Prop onClick is a new function.", Cause("Clicker"));
        Assert.Equal("It's new on the page.", Cause("Kept")); // [Memo] skipped it
        Assert.Equal("<InspectedApp> above it rendered. Its own props are equal. Unneeded.", Cause("Counters"));

        _host.Click("tint");
        Assert.Equal("Context Tint changed. \"red\" > \"blue\"", Cause("Kept"));

        _host.Click("other");
        Assert.Equal("State UseState changed. 0 > 1", Cause("InspectedApp"));
        Assert.Equal([4, 0, 4, 2, 4, 4], Tree.Select(item => item.GetProperty("count").GetInt32()));
    }

    [Fact]
    public void The_app_itself_can_be_the_cause()
    {
        _host.Render(Label.Create("a"));
        _host.Render(Label.Create("a"));
        Assert.Equal("The app called Render again. Its own props are equal. Unneeded.", Cause("Label"));
    }

    [Fact]
    public void Data_that_arrives_is_a_cause()
    {
        var data = new TaskCompletionSource<int>();
        _host.Render(Suspense.Create("wait", [Loaded.Create(() => data.Task)]));
        Assert.Equal(["Suspense waiting", "Loaded loading"], Tree.Select(item => $"{item.GetProperty("name")} {item.GetProperty("tag")}"));
        Assert.Equal(["answer = loading… (UseTask)"], Values("Loaded", "hooks"));

        data.SetResult(42);
        _host.Settle();
        Assert.Equal(["answer = 42 (UseTask)", "after = true (UseState)"], Values("Loaded", "hooks"));
        Assert.Equal("The data of answer arrived.", Cause("Loaded"));
    }

    [Fact]
    public void A_query_is_one_hook()
    {
        var name = "Ann";
        var query = new Query<string>(() => Task.FromResult(name));
        _host.Render(Probe.Create(() => UseTask(query)));
        _host.Settle();
        name = "Bob";
        query.Invalidate();
        _host.Settle();
        Assert.Equal([" = \"Bob\" (UseTask)"], Values("Probe", "hooks"));
        Assert.Equal("State UseTask changed. \"Ann\" > \"Bob\"", Cause("Probe"));
    }

    [Fact]
    public void An_unfinished_transition_does_not_count()
    {
        Setter<int> set = null!;
        _host.Render(Probe.Create(() =>
        {
            (var count, set) = UseState(0);
            return Html.div(null, Label.Create($"{count}"), Label.Create("second"));
        }));
        _host.Tick = TimeSpan.FromMilliseconds(5);
        StartTransition(() => set(1));
        _host.ContinueTransition();
        Assert.Equal([" = 0 (UseState)"], Values("Probe", "hooks"));
        Assert.All(Tree, item => Assert.Equal(1, item.GetProperty("count").GetInt32()));
        set.Update(count => count + 5); // which throws the transition's render away
        _host.Root.Flush();
        Assert.Equal("State UseState changed. 0 > 5", Cause("Probe"));
        _host.Settle();
        Assert.Equal("State UseState changed. 5 > 6", Cause("Probe"));
        Assert.All(Tree, item => Assert.Equal(3, item.GetProperty("count").GetInt32()));
    }

    [Fact]
    public void An_element_leads_to_its_component()
    {
        _host.Render(InspectedApp.Create());
        var place = JsonDocument.Parse(_host.Root.DescribePlace(IdOf("Clicker"))).RootElement;
        var node = Assert.Single(place.GetProperty("nodes").EnumerateArray()).GetInt32();
        Assert.Contains("\"name\":\"Clicker\"", _host.Root.DescribeComponentOf(node));
        Assert.Equal("", _host.Root.DescribeComponentOf(9999));
        _host.Render(null);
        Assert.Equal(("[]", ""), (_host.Root.DescribeTree(), _host.Root.DescribePlace(place.GetProperty("id").GetInt32())));
    }

    private sealed class Rude
    {
        public override string ToString() => throw new InvalidOperationException();
    }

    public static TheoryData<object?, string> Shown => new()
    {
        { null, "null" },
        { "x", "\"x\"" },
        { 1.5, "1.5" },
        { DayOfWeek.Monday, "DayOfWeek.Monday" },
        { new[] { 1, 2 }, "int[] (2) [1, 2]" },
        { Enumerable.Range(0, 20).ToList(), "List<int> (20) [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, …]" },
        { new HashSet<string> { "a" }, "HashSet<string> (1) [\"a\"]" },
        { new Dictionary<string, int> { ["a"] = 1 }, "Dictionary<string, int> (1) [\"a\": 1]" },
        { (1, "a"), "(1, \"a\")" },
        { new { Id = 1 }, "{ Id = 1 }" },
        { new Person("Ann", 30), "Person { Name = \"Ann\", Age = 30, Friend = null }" },
        { new Action<int>(_ => { }), "Action<int>" },
        { new object(), "object" },
        { new Uri("https://a.b/"), "https://a.b/" },
        { new Rude(), "Rude (InvalidOperationException)" },
        { Html.div(null), "<div>" },
        { Label.Create("a"), "<Label>" },
        { Children.Create(["a", null]), "[\"a\", null]" },
        { Enumerable.Range(0, 3).Where(i => i > 0), "IteratorSelectIterator" },
    };

    [Theory, MemberData(nameof(Shown))]
    public void Values_are_shown_as_text(object? value, string text)
    {
        if (text == "IteratorSelectIterator") Assert.DoesNotContain("[", ShownValue.Of(value).Text); // it isn't gone through
        else Assert.Equal(text, ShownValue.Of(value).Text);
    }

    [Fact]
    public void Records_in_a_circle_end()
    {
        var ann = new Person("Ann", 30);
        ann.Friend = ann;
        Assert.EndsWith("Friend = Person { … } } } }", ShownValue.Of(ann).Text);
    }
}
