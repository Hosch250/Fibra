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

    private static bool _hasUpdates;

    /// <summary>Loaded while <see cref="LoadAsync"/> runs, and their styles aren't shown yet.</summary>
    private static readonly List<Assembly> Unread = [];
    private static int _loads;

    /// <summary>Called before the app starts.</summary>
    [SupportedOSPlatform("browser")]
    public static void Start()
    {
        AppDomain.CurrentDomain.AssemblyLoad += (_, load) => OnLoad(load.LoadedAssembly);
        var loader = LazyAssembly.Loader;
        LazyAssembly.Loader = name => LoadAsync(loader(name));
    }

    /// <summary>Found by its name.</summary>
    /// <param name="types">Those with changed code. Null when that isn't known.</param>
    [SupportedOSPlatform("browser")]
    public static void UpdateApplication(Type[]? types)
    {
        _hasUpdates = true;
        var code = types?.Where(type => !IsStylesheet(type)).ToArray();
        // Changed styles need no rendering.
        if (code is not { Length: 0 }) Dom.Reload(code);
    }

    /// <summary>
    /// For edits from before the assembly was there, such as that of a [Lazy] component. .NET changes its code as it loads, but
    /// doesn't call <see cref="UpdateApplication"/> for that.
    /// </summary>
    [SupportedOSPlatform("browser")]
    private static async void OnLoad(Assembly assembly)
    {
        // .NET's own handler of the event can come after this one.
        await Task.Yield();
        if (!_hasUpdates || assembly.IsDynamic) return;
        if (_loads > 0) Unread.Add(assembly);
        else ShowStyles(assembly);
    }

    /// <summary>
    /// A [Lazy] component's assemblies arrive in any order. .NET can never use a type again that was read before the assembly of
    /// its base type was there, so this waits for all of them.
    /// </summary>
    [SupportedOSPlatform("browser")]
    private static async Task LoadAsync(Task load)
    {
        _loads++;
        try { await load; }
        finally { _loads--; }
        if (_loads > 0) return;
        Unread.ForEach(ShowStyles);
        Unread.Clear();
    }

    [SupportedOSPlatform("browser")]
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Publishing removes it.")]
    private static void ShowStyles(Assembly assembly)
    {
        try
        {
            foreach (var type in assembly.GetTypes()) IsStylesheet(type);
        }
        // It needs an assembly that isn't there, such as one that couldn't be downloaded. Without this, the app would end.
        catch (Exception error) when (error is IOException or TypeLoadException or ReflectionTypeLoadException) { }
    }

    /// <summary>Shows the styles if the type has the text of a CSS file.</summary>
    [SupportedOSPlatform("browser")]
    private static bool IsStylesheet(Type type)
    {
        if (type.GetCustomAttribute<StylesheetAttribute>() is not { } file) return false;
        var css = (string)type.GetProperty("Css")!.GetValue(null)!;
        var folder = type.Assembly == Assembly.GetEntryAssembly() ? "" : $"_content/{type.Assembly.GetName().Name}";
        Dom.UpdateStyles(folder, file.Path, css);
        return true;
    }
}
