namespace Fibra;

/// <summary>What DevTools asks a root. Each answer is JSON, or "" when what it's about is gone.</summary>
public sealed partial class Root
{
    /// <summary>Null when the app runs without DevTools.</summary>
    internal Inspector? Inspector { get; set; }

    internal string DescribeTree() => Inspect(() => InspectorJson.Tree(_tree, Inspector!.Commit));
    internal string DescribeDetails(int id) => Inspect(() => InspectedTree.Find(_tree, id) is { } fiber ? InspectorJson.Details(fiber) : "");
    internal string DescribePlace(int id) => Inspect(() => InspectedTree.Find(_tree, id) is { } fiber ? InspectorJson.Place(fiber) : "");
    internal string DescribeComponentOf(int node) => Inspect(() =>
        _committer.Elements.TryGetValue(node, out var element) && InspectedTree.ComponentOf(element) is { } fiber ? InspectorJson.Place(fiber) : "");

    internal string DescribeRenders(RecordedUpdate update) => Inspect(() => RecordingJson.Renders(update));
    internal string DescribeHighlights() => Inspect(() => Inspector!.Highlights is { } highlights ? RecordingJson.Highlights(highlights.Take()) : "");

    private string Inspect(Func<string> describe)
    {
        if (Inspector is null) return "";
        // Without what a transition has rendered so far, which isn't on the page.
        _transition.Park();
        return describe();
    }
}
