using System.Text.Json.Nodes;
using File = System.IO.File;

namespace Fibra.Tests;

/// <summary>What a new user does: installs the templates, makes a project and builds it, all from the packages.</summary>
public sealed class TemplateTests : IDisposable
{
    private static readonly string Repo = Path.GetFullPath(Path.Combine(TestProject.Source, ".."));

    // Kept between runs, or each run would download .NET's packages for the browser again.
    private static readonly string Cache = Path.Combine(Repo, "artifacts/template-test-cache");

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("fibra-templates-");

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public async Task New_projects_build()
    {
        await PackAsync();
        await NewAsync("install", Directory.GetFiles(_folder.FullName, "Fibra.Templates.*.nupkg").Single());

        // Neither name can be a namespace.
        await NewAsync("fibra", "-n", "My App");
        await RunAsync("build", "My App");
        AssertHasLaunchProfile();
        await NewAsync("fibra-lib", "-n", "acme-ui");
        await RunAsync("pack", "acme-ui");
        await NewAsync("fibra-test", "-n", "My App.Tests");
        await TestAsync();

        // The logger that comes with the project finds its wording in the package.
        File.WriteAllText(PathOf("My App/Page.csxm"), "Node Title(string text) => <h1>{text}</h1>;\nNode Page() => <Title/>;");
        var (succeeded, output) = await Dotnet.RunAsync(_folder.FullName, "build", "My App");
        Assert.False(succeeded);
        Assert.Contains("<Title> is missing the required prop 'text'.", output);
    }

    /// <summary>For F5 in an editor. Each app gets a port of its own, and only with an inspectUri does the debugger attach.</summary>
    private void AssertHasLaunchProfile()
    {
        var settings = JsonNode.Parse(File.ReadAllText(PathOf("My App/Properties/launchSettings.json")))!;
        var profile = settings["profiles"]!["My App"]!;
        Assert.InRange(new Uri((string)profile["applicationUrl"]!).Port, 5100, 5300);
        Assert.NotNull(profile["inspectUri"]);
        Assert.True(File.Exists(PathOf("My App/.vscode/launch.json")));
    }

    /// <summary>The project's own example, and a test of a component in the app, which isn't public.</summary>
    private async Task TestAsync()
    {
        await RunAsync("add", "My App.Tests", "reference", "My App");
        File.WriteAllText(PathOf("My App.Tests/AppTests.csxm"), """
            public class AppTests {
              [Fact]
              public void Shows_the_counter() {
                var screen = Render(<App/>);
                screen.GetByRole("link", "Counter").Click();
                Assert.Equal("Clicks: 0", screen.GetByRole("button").Text);
              }
            }
            """);
        var (succeeded, output) = await Dotnet.RunAsync(_folder.FullName, "test", "My App.Tests");
        Assert.True(succeeded, output);
        Assert.Contains("Passed:     2", output);
    }

    private string PathOf(string name) => Path.Combine(_folder.FullName, name);

    /// <summary>Packs what the solution's build made, and makes the folder a place that gets Fibra from there.</summary>
    private async Task PackAsync()
    {
        string[] names = ["Browser", "Core", "Html", "Dom", "Router", "Sdk", "Testing", "Templates"];
        var projects = string.Join(";", names.Select(name => $"{TestProject.Source}/Fibra.{name}/Fibra.{name}.csproj"));
        File.WriteAllText(PathOf("pack.proj"), $"""
            <Project>
              <Target Name="Build">
                <MSBuild Projects="{projects}" Targets="Pack" BuildInParallel="true"
                         Properties="Configuration={TestProject.Configuration};NoBuild=true;PackageOutputPath={_folder.FullName}" />
              </Target>
            </Project>
            """);
        await RunAsync("build", "pack.proj");

        // The version stays the same between builds, and NuGet would keep the old packages.
        foreach (var old in Directory.CreateDirectory(Cache).GetDirectories("fibra.*")) old.Delete(recursive: true);
        File.WriteAllText(PathOf("nuget.config"), $"""
            <configuration>
              <config><add key="globalPackagesFolder" value="{Cache}" /></config>
              <packageSources>
                <clear />
                <add key="fibra" value="{_folder.FullName}" />
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
              </packageSources>
              <packageSourceMapping>
                <clear />
                <packageSource key="fibra"><package pattern="Fibra.*" /></packageSource>
                <packageSource key="nuget.org"><package pattern="*" /></packageSource>
              </packageSourceMapping>
            </configuration>
            """);
    }

    /// <summary>"dotnet new" with settings of its own, so that the user's templates stay as they are.</summary>
    private Task NewAsync(params string[] arguments) => RunAsync(["new", .. arguments, "--debug:custom-hive", PathOf("hive")]);

    private async Task RunAsync(params string[] arguments)
    {
        var (succeeded, output) = await Dotnet.RunAsync(_folder.FullName, arguments);
        Assert.True(succeeded, $"dotnet {string.Join(" ", arguments)}\n{output}");
    }
}
