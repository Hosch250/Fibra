using System.Text;
using System.Text.Json;

namespace Fibra;

/// <summary>What the panel gets. The other side is wwwroot/devtools.</summary>
internal static class InspectorJson
{
    /// <summary>All rows of the tree, from top to bottom.</summary>
    public static string Tree(Fiber tree, int commit) => Write(json =>
    {
        json.WriteStartArray();
        foreach (var (fiber, depth) in InspectedTree.Below(tree))
        {
            var info = Inspector.InfoOf(fiber);
            json.WriteStartObject();
            WriteNameAndTag(json, fiber);
            json.WriteNumber("depth", depth);
            json.WriteNumber("count", info.Count);
            if (info.Commit == commit && info.Count > 0) json.WriteBoolean("isLast", true);
            json.WriteEndObject();
        }
        json.WriteEndArray();
    });

    public static string Details(Fiber fiber) => Write(json =>
    {
        json.WriteStartObject();
        WriteNameAndTag(json, fiber);
        if (SourcePlace.Of(fiber) is { } place) WritePlace(json, place);
        if (fiber.Info?.Last is { } render) WriteCause(json, RenderCause.Of(fiber, render));
        if (fiber.Pending is ContextElement context) WriteValues(json, "value", [("value", context.Shown, "")]);
        if (fiber is { Kind: FiberKind.Component, Pending: ComponentElement element })
        {
            WriteValues(json, "props", PropList.Of(element).Select(prop => (prop.Name, prop.Value, "")));
            WriteValues(json, "hooks", HookList.Of(fiber).Select(hook => (hook.Variable ?? "", hook.Cell is IInspectable cell ? cell.Shown : hook.Cell, hook.Hook)));
            WriteValues(json, "contexts", (fiber.ContextsRead ?? []).Select(type => (ComponentNames.Of(type), ContextValue.For(fiber, type), "")));
        }
        json.WriteEndObject();
    });

    /// <summary>A component and where it is on the page.</summary>
    public static string Place(Fiber fiber) => Write(json =>
    {
        json.WriteStartObject();
        WriteName(json, fiber);
        WriteNodes(json, fiber);
        json.WriteEndObject();
    });

    private static void WritePlace(Utf8JsonWriter json, (string Path, int Line) place)
    {
        json.WriteStartObject("place");
        json.WriteString("path", place.Path);
        json.WriteNumber("line", place.Line);
        json.WriteEndObject();
    }

    public static void WriteNodes(Utf8JsonWriter json, Fiber fiber)
    {
        json.WriteStartArray("nodes");
        foreach (var node in InspectedTree.NodesOf(fiber)) json.WriteNumberValue(node);
        json.WriteEndArray();
    }

    public static void WriteName(Utf8JsonWriter json, Fiber fiber)
    {
        json.WriteNumber("id", Inspector.InfoOf(fiber).Id);
        json.WriteString("name", InspectedTree.NameOf(fiber));
        if (InspectedTree.KeyOf(fiber) is { } key) json.WriteString("key", key);
    }

    private static void WriteNameAndTag(Utf8JsonWriter json, Fiber fiber)
    {
        WriteName(json, fiber);
        var tag = fiber switch
        {
            { IsSuspended: true } => "loading",
            { Kind: FiberKind.Context } => "context",
            { Kind: FiberKind.Suspense, Suspense.IsWaiting: true } => "waiting",
            { Kind: FiberKind.ErrorBoundary, Boundary.ShowsFallback: true } => "failed",
            { Pending: ComponentElement { IsMemo: true } } => "Memo",
            _ => null,
        };
        if (tag is not null) json.WriteString("tag", tag);
    }

    public static void WriteCause(Utf8JsonWriter json, RenderCause cause)
    {
        json.WriteBoolean("isUnneeded", cause.IsUnneeded);
        json.WriteStartArray("changes");
        foreach (var change in cause.Changes)
        {
            json.WriteStartObject();
            json.WriteString("text", change.Text);
            if (change.Before is { } before) WriteValue(json, "before", before);
            if (change.After is { } after) WriteValue(json, "after", after);
            json.WriteEndObject();
        }
        json.WriteEndArray();
    }

    private static void WriteValues(Utf8JsonWriter json, string list, IEnumerable<(string Name, object? Value, string Note)> values)
    {
        json.WriteStartArray(list);
        foreach (var (name, value, note) in values)
        {
            json.WriteStartObject();
            json.WriteString("name", name);
            json.WriteString("note", note);
            WriteValue(json, "value", ShownValue.Of(value));
            json.WriteEndObject();
        }
        json.WriteEndArray();
    }

    private static void WriteValue(Utf8JsonWriter json, string name, ShownValue value)
    {
        json.WriteStartObject(name);
        json.WriteString("text", value.Text);
        json.WriteString("kind", value.Kind);
        json.WriteEndObject();
    }

    public static string Write(Action<Utf8JsonWriter> write)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream)) write(json);
        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }
}
