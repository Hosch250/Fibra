using System.Reflection;

namespace Fibra;

/// <summary>What DevTools asks a root. Each description is JSON, or "" when what it's about is gone.</summary>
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

    /// <summary>Sets a state as the component itself would.</summary>
    /// <param name="hook">Its place in the list that the panel has.</param>
    /// <returns>What's wrong with the text, or "".</returns>
    internal string SetState(int id, int hook, string text) => Change(id, fiber =>
    {
        if (HookList.Of(fiber).ElementAtOrDefault(hook)?.Cell is ISettable state) state.Set(TypedValue.Parse(state.Type, text));
    });

    /// <summary>Renders a component with another value for one prop. What's above it knows nothing of that, and gives it the old one again.</summary>
    /// <inheritdoc cref="SetState"/>
    internal string SetProp(int id, string name, string text) => Change(id, fiber =>
    {
        var element = (ComponentElement)fiber.Pending!;
        if (PropList.Of(element).FirstOrDefault(prop => prop.Name == name) is not { } prop) return;
        var changed = PropList.Change(element, prop, TypedValue.Parse(prop.Property.PropertyType, text));
        // First, because this takes back what a transition has rendered so far.
        fiber.RequestUpdate();
        fiber.Pending = Inspector.InfoOf(fiber).Changed = changed;
    });

    private string Change(int id, Action<Fiber> change) => Inspect(() =>
    {
        if (InspectedTree.Find(_tree, id) is not { Kind: FiberKind.Component } fiber) return "";
        using var cause = Inspector!.Triggers?.During("Changed in DevTools");
        try { change(fiber); }
        // Also from the app's own code, such as the comparer of a state.
        catch (Exception error) { return (error as TargetInvocationException)?.InnerException?.Message ?? error.Message; }
        return "";
    });

    private string Inspect(Func<string> describe)
    {
        if (Inspector is null) return "";
        // Without what a transition has rendered so far, which isn't on the page.
        _transition.Park();
        return describe();
    }
}
