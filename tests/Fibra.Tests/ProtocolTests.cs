using System.Runtime.CompilerServices;
using System.Text;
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

    [Fact]
    public void A_commit_has_each_name_once()
    {
        var buffer = new DomBuffer();
        for (var node = 1; node <= 3; node++)
        {
            buffer.CreateElement(node, "section", isSvg: false);
            buffer.SetAttribute(node, "title", $"{node}");
        }
        var bytes = buffer.Take();

        Assert.Equal((1, 1), (Count(bytes, "section"), Count(bytes, "title")));
        Assert.Equal(["1", "2", "3"], Read(bytes).Select(node => node.Attributes["title"]));
    }

    [Fact]
    public void Each_commit_can_be_read_without_those_before_it()
    {
        var buffer = new DomBuffer();
        buffer.CreateElement(1, "div", isSvg: false);
        buffer.SetAttribute(1, "title", "a");
        buffer.Take(); // as if it had failed
        buffer.CreateElement(1, "p", isSvg: false);
        buffer.SetAttribute(1, "class", "b");
        buffer.SetAttribute(1, "title", "p");
        buffer.RemoveAttribute(1, "class");
        buffer.SetStyle(1, "color", "red");
        Assert.Equal("""<p title="p" style="color: red"></p>""", Assert.Single(Read(buffer.Take())).Html);
    }

    private static int Count(byte[] bytes, string name) => Regex.Count(Encoding.UTF8.GetString(bytes), name);

    private static IEnumerable<FakeNode> Read(byte[] bytes)
    {
        Dictionary<int, FakeNode> nodes = [];
        new CommitReader(bytes, nodes, [], []).Apply();
        return nodes.Values;
    }

    private static string CommitScript([CallerFilePath] string path = "") =>
        Path.Combine(Path.GetDirectoryName(path)!, "../../src/Fibra.Dom/wwwroot/commit.js");
}
