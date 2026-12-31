using System.Diagnostics.CodeAnalysis;

namespace Fibra;

/// <summary>Whether the app has DevTools: a panel in the page that shows its components (spec 7.1).</summary>
internal static class DevTools
{
    /// <summary>Whether the app has the code. Fibra.Sdk.targets turns it off for Release builds, and publishing then removes it.</summary>
    [FeatureSwitchDefinition("Fibra.DevTools")]
    public static bool IsSupported { get; } = !AppContext.TryGetSwitch("Fibra.DevTools", out var isSupported) || isSupported;

    public static bool AreOn => IsSupported && DevelopmentWarnings.IsDevelopment;
}
