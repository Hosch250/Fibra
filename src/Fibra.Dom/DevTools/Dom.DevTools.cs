using System.Runtime.InteropServices.JavaScript;

namespace Fibra;

/// <summary>Connects DevTools to its panel, wwwroot/devtools.</summary>
public static partial class Dom
{
    private static void StartDevTools(Root root)
    {
        root.Inspector = new(JsUpdateDevTools);
        JsStartDevTools();
    }

    [JSImport("startDevTools", "fibra-dom")]
    private static partial void JsStartDevTools();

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
}
