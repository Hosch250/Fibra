using Fibra.LanguageServer.Features;
using Fibra.LanguageServer.Protocol;

namespace Fibra.LanguageServer.Tests;

/// <summary>The list that Visual Studio and Rider show for a search that starts in a .cs file.</summary>
public class AllReferencesTests
{
    private const string Todo = "namespace App;\npublic record Todo(string Ti$$tle)\n{\n    public string Short() => Title[..3];\n    public static readonly Todo Empty = new(Title: \"\");\n}\n";

    private static async Task<AllReferences?> FindAsync(TestWorkspace workspace, params DocumentItem[] unsaved) =>
        await workspace.AtCaretAsync((snapshot, path, position, cancel) => AllReferencesFinder.FindAsync(snapshot, path, position, unsaved, cancel));

    private static async Task<AllReferences?> FindAsync(params (string Name, string Marked)[] files) => await FindAsync(await TestWorkspace.CreateAsync(files));

    /// <summary>As "Code.cs:3 Todo.Short: public string Short() => [Title][..3];".</summary>
    private static List<string> Describe(AllReferences? found) => [.. found!.References.Select(r =>
        $"{Path.GetFileName(Conversions.ToPath(r.Location.Uri))}:{r.Location.Range.Start.Line} {r.Type}.{r.Member}: {string.Concat(r.Line.Select(part => part.IsReference ? $"[{part.Text}]" : part.Text))}")];

    [Fact]
    public async Task Has_the_code_of_both_kinds_of_files()
    {
        var found = await FindAsync(("Test.csxm", "Node Row(Todo todo) =>\n    <p>{todo.Title}</p>;\n\nclass Rows\n{\n    public string First(Todo a) => a.Title;\n}"), ("Code.cs", Todo));
        Assert.Equal("Todo.Title", found!.Symbol);
        Assert.Equal([
            "Code.cs:3 Todo.Short: public string Short() => [Title][..3];",
            "Code.cs:4 Todo.Empty: public static readonly Todo Empty = new([Title]: \"\");",
            "Test.csxm:1 .Row: <p>{todo.[Title]}</p>;",
            "Test.csxm:5 Rows.First: public string First(Todo a) => a.[Title];",
        ], Describe(found));
        Assert.All(found.References, reference => Assert.Equal("App", reference.Project));
    }

    [Fact]
    public async Task Colors_code_but_not_HTML()
    {
        var found = await FindAsync(("Test.csxm", "Node Row(Todo todo) => <p><Text text={todo.Title}></Text></p>;\nNode Text(string text) => <b>{text}</b>;"), ("Code.cs", Todo));
        var line = found!.References.Single(r => r.Location.Uri.EndsWith(".csxm")).Line;
        Assert.Contains(new("Title", "property name", true), line);
        Assert.Contains(new("todo", "parameter name", false), line);
        Assert.Equal(2, line.Count(part => part == new CodePart("Text", "class name", false)));
        Assert.DoesNotContain(line, part => part.Text == "p" && part.Classification != "text");
    }

    [Fact]
    public async Task Has_the_declaration_when_it_is_not_in_a_cs_file() => Assert.Equal(
        ["Code.cs:1 Page.Show: class Page { Node Show() => [Card].Create(\"x\"); }", "Test.csxm:0 .Card: Node [Card](string title) => <p>{title}</p>;"],
        Describe(await FindAsync(("Test.csxm", "Node Card(string title) => <p>{title}</p>;"), ("Code.cs", "namespace App;\nclass Page { Node Show() => $$Card.Create(\"x\"); }"))));

    [Fact]
    public async Task Has_the_class_in_the_CSS_file() => Assert.Equal(["Card.module.css:0 .: .[big] { color: red }", "Code.cs:1 Page.Big: class Page { string Big => CardStyles.[Big]; }"],
        Describe(await FindAsync(("Test.csxm", "Node A() => <p/>;"), ("Card.module.css", ".big { color: red }"), ("Code.cs", "namespace App;\nclass Page { string Big => CardStyles.B$$ig; }"))));

    [Fact]
    public async Task Leaves_the_rest_to_the_editor()
    {
        Assert.Null(await FindAsync(("Test.csxm", "Node Row(Todo todo) => <p>{todo.Short()}</p>;"), ("Code.cs", Todo)));
        Assert.Null(await FindAsync(("Test.csxm", "Node A() => <p/>;"), ("Code.cs", "namespace App;\n$$\nclass B;")));
    }

    [Fact]
    public async Task Knows_what_is_not_saved()
    {
        var workspace = await TestWorkspace.CreateAsync(("Test.csxm", "Node Row(Todo todo) => <p>{todo.Title}</p>;"), ("Code.cs", Todo), ("Other.cs", "namespace App;"));
        var other = new DocumentItem(Conversions.ToUri(TestWorkspace.FullPath("Other.cs")), "namespace App;\nclass Other { string A(Todo todo) => todo.Title; }");
        Assert.Contains("Other.cs:1 Other.A: class Other { string A(Todo todo) => todo.[Title]; }", Describe(await FindAsync(workspace, other)));
    }
}
