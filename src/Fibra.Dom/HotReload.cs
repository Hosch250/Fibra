using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Metadata;
using System.Runtime.Versioning;

[assembly: MetadataUpdateHandler(typeof(Fibra.HotReload))]

namespace Fibra;

/// <summary>Shows changed code on the page (spec 6.5). "dotnet watch" has .NET replace the code in the running app, and .NET then calls this.</summary>
internal static class HotReload
{
    /// <summary>.NET's own switch. Publishing turns it off, and then removes the code.</summary>
    [FeatureSwitchDefinition("System.Reflection.Metadata.MetadataUpdater.IsSupported")]
    public static bool IsSupported { get; } = !AppContext.TryGetSwitch("System.Reflection.Metadata.MetadataUpdater.IsSupported", out var isSupported) || isSupported;

    /// <summary>Found by its name.</summary>
    /// <param name="types">Those with changed code. Null when that isn't known.</param>
    [SupportedOSPlatform("browser")]
    public static void UpdateApplication(Type[]? types)
    {
        var code = types?.Where(type => !IsStylesheet(type)).ToArray();
        // Changed styles need no rendering.
        if (code is not { Length: 0 }) Dom.Reload(code);
    }

    /// <summary>Shows the styles if the type has the text of a CSS file.</summary>
    [SupportedOSPlatform("browser")]
    private static bool IsStylesheet(Type type)
    {
        if (type.GetCustomAttribute<StylesheetAttribute>() is not { } file) return false;
        var css = (string)type.GetProperty("Css")!.GetValue(null)!;
        Dom.UpdateStyles(type.Assembly.GetName().Name!, file.Path, css);
        return true;
    }
}
