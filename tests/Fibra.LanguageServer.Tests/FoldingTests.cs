using Fibra.LanguageServer.Features;

namespace Fibra.LanguageServer.Tests;

public class FoldingTests
{
    /// <summary>The lines are counted from 0. "2-4 comment" keeps line 2 and hides 3 and 4.</summary>
    private static async Task ExpectFolds(string source, params string[] expected)
    {
        var workspace = await TestWorkspace.CreateAsync(source);
        var found = Folding.Of(workspace.File.Text, workspace.File.Lowered.Syntax, workspace.Snapshot.ProjectOf(workspace.File).ParseOptions);
        Assert.Equal(expected, found.Select(f => $"{f.StartLine}-{f.EndLine} {f.Kind}".TrimEnd()));
    }

    [Fact]
    public Task Markup_and_the_code_in_it() => ExpectFolds(
        """
        Node A(int[] items) {
          return (
            <ul
              className="x">
              {items.Select(i => (
                <li key={i} onClick={() => {
                  Go(i);
                }}>
                  {i}
                </li>
              ))}
              <img
                src="a"
              />
              <>
                text
              </>
            </ul>
          );
        }
        """,
        "0-18", "1-17", "2-16", "4-9", "5-8", "11-12", "14-15");

    [Fact]
    public Task Close_tags_after_text() => ExpectFolds("Node A() => <p>\n  a\n  b</p>;", "0-2");

    [Fact]
    public Task Code_with_braces_on_their_own_line() => ExpectFolds(
        """
        class A
        {
            int B(int x)
            {
                if (x > 0) {
                    return 1;
                } else {
                    return 2;
                }
            }
        }
        """,
        "0-9", "2-8", "4-5", "6-7");

    [Fact]
    public Task Directives_and_comments() => ExpectFolds(
        """
        using System.Text;
        using System.Xml;

        #region Pages
        // One
        // Two
        Node A() => <p/>; // Three
        // Four

        /// <summary>
        /// B.
        /// </summary>
        Node B() => (
          <p>
            {/* Five
                six */}
          </p>
        );
        /* Seven
           eight */
        #endregion
        """,
        "0-1 imports", "3-20 region", "4-5 comment", "9-11 comment", "12-16", "13-15", "14-15 comment", "18-19 comment");

    [Theory]
    [InlineData("Node A() {\n  return <p>\n    {x\n  ;\n}")]
    [InlineData("Node A() => <p\n")]
    [InlineData("Node A() {\n  )\n  (\n}\n#region x\n#region\n")]
    [InlineData("")]
    public async Task Half_typed_code(string source)
    {
        var workspace = await TestWorkspace.CreateAsync(source);
        var lines = workspace.File.Text.Lines.Count;
        Assert.All(Folding.Of(workspace.File.Text, workspace.File.Lowered.Syntax, workspace.Snapshot.ProjectOf(workspace.File).ParseOptions),
            fold => Assert.InRange(fold.EndLine, fold.StartLine + 1, lines - 1));
    }
}
