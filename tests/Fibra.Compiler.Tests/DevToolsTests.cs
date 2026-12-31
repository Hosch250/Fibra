namespace Fibra.Compiler.Tests;

/// <summary>What the generated code has for DevTools (spec 7.1).</summary>
public class DevToolsTests
{
    private const string Source = "\n/// <summary>One.</summary>\npublic Node A() => <p/>;\n\nNode B<T>(T item) where T : class {\n  return <A/>;\n}";

    private static async Task<string[]> FindPlaces(bool signaturesOnly, bool hasDevTools)
    {
        var result = await Harness.Compile(new() { ["Ui/A.csxm"] = Source }, signaturesOnly, hasDevTools: hasDevTools);
        Assert.Empty(result.Diagnostics);
        return [.. result.Compilation.SyntaxTrees.SelectMany(tree => tree.ToString().Split('\n')).Where(line => line.Contains("__Place")).Select(line => line.Trim())];
    }

    [Fact]
    public async Task Components_know_their_file_and_line() => Assert.Equal(
        [
            "private static (string Path, int Line) __Place => (\"/app/Ui/A.csxm\", 3);",
            "private static (string Path, int Line) __Place => (\"/app/Ui/A.csxm\", 5);",
        ],
        await FindPlaces(signaturesOnly: false, hasDevTools: true));

    /// <summary>A published app must not have the paths of the computer that built it.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Only_builds_with_DevTools_have_paths(bool signaturesOnly, bool hasDevTools) =>
        Assert.Empty(await FindPlaces(signaturesOnly, hasDevTools));
}
