namespace Fibra;

/// <summary>What the panel gets about recorded renders, and about those to highlight.</summary>
internal static class RecordingJson
{
    /// <summary>The updates that the panel doesn't have yet, and the number of the oldest one that is still there.</summary>
    /// <param name="after">The number of the last one that the panel has.</param>
    public static string Updates(Recording recording, int after) => InspectorJson.Write(json =>
    {
        json.WriteStartObject();
        json.WriteNumber("first", recording.First);
        json.WriteStartArray("updates");
        foreach (var update in recording.After(after))
        {
            json.WriteStartObject();
            json.WriteNumber("number", update.Number);
            json.WriteString("trigger", update.Trigger);
            json.WriteNumber("count", update.Renders.Count);
            json.WriteNumber("time", update.Time.TotalMilliseconds);
            json.WriteEndObject();
        }
        json.WriteEndArray();
        json.WriteEndObject();
    });

    /// <summary>The renders of one update, with their causes.</summary>
    public static string Renders(RecordedUpdate update) => InspectorJson.Write(json =>
    {
        json.WriteStartArray();
        foreach (var (fiber, render) in update.Renders)
        {
            json.WriteStartObject();
            InspectorJson.WriteName(json, fiber);
            json.WriteNumber("root", update.Root);
            json.WriteNumber("count", render.Count);
            json.WriteNumber("time", render.Now.Time.TotalMilliseconds);
            if (fiber.IsRemoved) json.WriteBoolean("isGone", true);
            InspectorJson.WriteCause(json, RenderCause.Of(fiber, render));
            json.WriteEndObject();
        }
        json.WriteEndArray();
    });

    /// <summary>Components, where they are on the page, and how often each has rendered.</summary>
    public static string Highlights(IEnumerable<(Fiber Fiber, int Count)> renders) => InspectorJson.Write(json =>
    {
        json.WriteStartArray();
        foreach (var (fiber, count) in renders)
        {
            json.WriteStartObject();
            InspectorJson.WriteName(json, fiber);
            json.WriteNumber("count", count);
            InspectorJson.WriteNodes(json, fiber);
            json.WriteEndObject();
        }
        json.WriteEndArray();
    });
}
