using System.Runtime.InteropServices.JavaScript;

namespace Fibra;

/// <summary>Connects DevTools to its panel, wwwroot/devtools.</summary>
public static partial class Dom
{
    /// <summary>The last one. It stays after its end, so that the panel can show it.</summary>
    private static Recording? _recording;
    private static bool _isRecording, _isHighlighting;

    private static void StartDevTools(int id, Root root)
    {
        // From Fibra.DevTools.targets.
        if (JsStartDevTools(AppContext.GetData("Fibra.Editor") as string, AppContext.GetData("Fibra.Solution") as string)) Record(true);
        root.Inspector = new(JsUpdateDevTools) { Root = id };
        ApplyTo(root.Inspector);
    }

    private static void ApplyTo(Inspector inspector)
    {
        var recording = _isRecording ? _recording : null;
        if (inspector.Recording != recording) inspector.Recording = recording;
        inspector.Highlights = _isHighlighting ? inspector.Highlights ?? new() : null;
    }

    private static void ApplyToAll()
    {
        foreach (var root in Roots.Values)
            if (root.Inspector is { } inspector) ApplyTo(inspector);
    }

    /// <param name="editor">The one that the app was built in, if it's known.</param>
    /// <param name="solution">The path of the solution, if one was built.</param>
    /// <returns>Whether to record from the first render on.</returns>
    [JSImport("startDevTools", "fibra-dom")]
    private static partial bool JsStartDevTools(string? editor, string? solution);

    [JSImport("updateDevTools", "fibra-dom")]
    private static partial void JsUpdateDevTools();

    // Exports stay in a published app. Without the check in each, so would all of DevTools.
    [JSExport]
    internal static string DescribeTree(int root) => !DevTools.IsSupported ? "" : Find(root)?.DescribeTree() ?? "";

    [JSExport]
    internal static string DescribeDetails(int root, int component) => !DevTools.IsSupported ? "" : Find(root)?.DescribeDetails(component) ?? "";

    [JSExport]
    internal static string DescribePlace(int root, int component) => !DevTools.IsSupported ? "" : Find(root)?.DescribePlace(component) ?? "";

    [JSExport]
    internal static string DescribeComponentOf(int root, int node) => !DevTools.IsSupported ? "" : Find(root)?.DescribeComponentOf(node) ?? "";

    [JSExport]
    internal static string SetState(int root, int component, int hook, string text) => !DevTools.IsSupported ? "" : Find(root)?.SetState(component, hook, text) ?? "";

    [JSExport]
    internal static string SetProp(int root, int component, string name, string text) => !DevTools.IsSupported ? "" : Find(root)?.SetProp(component, name, text) ?? "";

    /// <summary>Starts a new recording, or ends it.</summary>
    [JSExport]
    internal static void Record(bool isOn)
    {
        if (!DevTools.IsSupported) return;
        if (isOn) _recording = new();
        _isRecording = isOn;
        ApplyToAll();
    }

    [JSExport]
    internal static string DescribeUpdates(int after) => !DevTools.IsSupported || _recording is null ? "" : RecordingJson.Updates(_recording, after);

    [JSExport]
    internal static string DescribeRenders(int update) =>
        !DevTools.IsSupported || _recording?.Find(update) is not { } found ? "" : found.Renders[0].Fiber.Root.DescribeRenders(found);

    [JSExport]
    internal static void HighlightRenders(bool isOn)
    {
        if (!DevTools.IsSupported) return;
        _isHighlighting = isOn;
        ApplyToAll();
    }

    [JSExport]
    internal static string DescribeHighlights(int root) => !DevTools.IsSupported ? "" : Find(root)?.DescribeHighlights() ?? "";
}
