using System.Text.RegularExpressions;
using File = System.IO.File;

namespace Fibra.Tests;

/// <summary>Fibra.Version.props is the place for the version. These name it too, for people to copy.</summary>
public partial class VersionTests
{
    private static readonly string Repo = Path.GetFullPath(Path.Combine(TestProject.Source, ".."));

    [Theory]
    [InlineData("README.md")]
    [InlineData("docs/guide.md")]
    [InlineData("samples/Packages/Shop/Shop.csproj")]
    [InlineData("samples/Packages/Acme.Ui/Acme.Ui.csproj")]
    public void Names_the_current_version(string file)
    {
        var current = Regex.Match(Read("src/Fibra.Sdk/Sdk/Fibra.Version.props"), "<FibraVersion>(.+)</FibraVersion>").Groups[1].Value;
        var named = Named().Matches(Read(file)).Select(m => m.Groups[1].Value).ToList();

        Assert.NotEmpty(named);
        Assert.All(named, version => Assert.Equal(current, version));
    }

    private static string Read(string file) => File.ReadAllText(Path.Combine(Repo, file));

    /// <summary>As in Fibra.Sdk/0.1.0, Fibra.Templates.0.1.0.nupkg, fibra-vscode-0.1.0.vsix and Include="Fibra.Sdk" Version="0.1.0".</summary>
    [GeneratedRegex("""\bfibra[a-z.-]*(?:[/.-]|" Version=")(\d+\.\d+\.\d+)""", RegexOptions.IgnoreCase)]
    private static partial Regex Named();
}
