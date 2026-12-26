using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using File = System.IO.File;

namespace Fibra.Tests;

/// <summary>The renderer and its JavaScript side have to number the operations of a commit in the same way.</summary>
public class ProtocolTests
{
    [Fact]
    public void The_operations_in_commit_js_are_in_the_order_of_the_enum()
    {
        var script = File.ReadAllText(CommitScript());
        var list = Regex.Match(script, @"const operations = \[\s*null,(.*?)^\];", RegexOptions.Singleline | RegexOptions.Multiline).Groups[1].Value;
        var names = Regex.Matches(list, @"^\s*/\* (\w+) \*/ \(root", RegexOptions.Multiline).Select(m => m.Groups[1].Value);

        Assert.Equal(Enum.GetValues<DomOperation>().Select((operation, i) => (i + 1, $"{operation}")), names.Select((name, i) => (i + 1, name)));
        Assert.Equal(Enumerable.Range(1, Enum.GetValues<DomOperation>().Length), Enum.GetValues<DomOperation>().Select(o => (int)o));
    }

    private static string CommitScript([CallerFilePath] string path = "") =>
        Path.Combine(Path.GetDirectoryName(path)!, "../../src/Fibra.Dom/wwwroot/commit.js");
}
