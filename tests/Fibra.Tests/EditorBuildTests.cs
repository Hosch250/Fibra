namespace Fibra.Tests;

/// <summary>What the SDK tells editors about a project. They read it without building.</summary>
public sealed class EditorBuildTests
{
    private static readonly string App = Path.GetFullPath(Path.Combine(TestProject.Source, "../samples/Counter"));

    [Theory]
    [InlineData("false")]
    [InlineData("true", "-p:DesignTimeBuild=true")]
    // Visual Studio and Rider, where hot reload while debugging needs the bodies.
    [InlineData("false", "-p:DesignTimeBuild=true", "-p:DevEnvDir=C:/VisualStudio/")]
    [InlineData("false", "-p:DesignTimeBuild=True", "-p:JetBrainsDesignTimeBuild=True")]
    public async Task Only_some_editors_get_components_without_bodies(string expected, params string[] properties) =>
        Assert.Equal(expected, await ReadAsync(["-getProperty:FibraSignaturesOnly", .. properties]));

    /// <summary>An IDE and our language server load the same project at the same time, with different settings.</summary>
    [Theory]
    [InlineData("CounterSample.DesignTime.editorconfig")]
    [InlineData("CounterSample.VisualStudio.editorconfig", "-p:DevEnvDir=C:/VisualStudio/")]
    [InlineData("CounterSample.Rider.editorconfig", "-p:JetBrainsDesignTimeBuild=True")]
    [InlineData("CounterSample.LanguageServer.editorconfig", "-p:DevEnvDir=C:/VisualStudio/", "-p:FibraLanguageServer=true")]
    public async Task Each_editor_has_a_settings_file_of_its_own(string expected, params string[] properties) =>
        Assert.EndsWith(expected, await ReadAsync(["-t:SeparateDesignTimeEditorConfig", "-getProperty:GeneratedMSBuildEditorConfigFile", "-p:DesignTimeBuild=true", .. properties]));

    /// <summary>Rider doesn't notice edits in .csxm and .css files, and would start the app with the old code.</summary>
    [Theory]
    [InlineData("true", "-p:DesignTimeBuild=True", "-p:JetBrainsDesignTimeBuild=True")]
    [InlineData("", "-p:DesignTimeBuild=true", "-p:DevEnvDir=C:/VisualStudio/")]
    [InlineData("")]
    public async Task Only_Rider_builds_before_each_start(string expected, params string[] properties) =>
        Assert.Equal(expected, await ReadAsync(["-getProperty:DisableFastUpToDateCheck", .. properties]));

    /// <summary>Without it, Visual Studio opens no browser.</summary>
    [Fact]
    public async Task Visual_Studio_takes_an_app_for_a_web_app() =>
        Assert.Contains("\"DotNetCoreWeb\"", await ReadAsync("-getItem:ProjectCapability"));

    /// <summary>Without these, Visual Studio and Rider don't change the code of a running app. Lock files need them in Release builds too.</summary>
    [Theory]
    [InlineData("Debug")]
    [InlineData("Release")]
    public async Task Apps_refer_to_the_packages_that_editors_look_for(string configuration)
    {
        var packages = await ReadAsync("-getItem:PackageReference", $"-p:Configuration={configuration}");
        Assert.Contains("\"Microsoft.AspNetCore.Components.Gateway\"", packages);
        Assert.Contains("\"Microsoft.AspNetCore.Components.WebAssembly.DevServer\"", packages);
        Assert.Contains("\"ExcludeAssets\": \"all\"", packages);
    }

    /// <summary>For DevTools, which opens files in it. The tests can run in a terminal of one of them, so that is always set.</summary>
    [Theory]
    [InlineData("vscode", "-p:TERM_PROGRAM=vscode")]
    [InlineData("rider", "-p:BuildingByReSharper=True")]
    [InlineData("rider", "-p:TERMINAL_EMULATOR=JetBrains-JediTerm")]
    [InlineData("visualstudio", "-p:BuildingInsideVisualStudio=true", "-p:DevEnvDir=C:/VisualStudio/")]
    [InlineData("", "-p:DevEnvDir=*Undefined*")]
    [InlineData("", "-p:TERM_PROGRAM=vscode", "-p:Configuration=Release")]
    public async Task The_app_knows_which_editor_built_it(string expected, params string[] properties) =>
        Assert.Equal(expected, await ReadAsync(["-getProperty:FibraEditor", "-p:TERM_PROGRAM=", "-p:TERMINAL_EMULATOR=", .. properties]));

    private static async Task<string> ReadAsync(params string[] arguments)
    {
        var (succeeded, output) = await Dotnet.RunAsync(App, ["msbuild", .. arguments]);
        Assert.True(succeeded, output);
        return output.Trim();
    }
}
