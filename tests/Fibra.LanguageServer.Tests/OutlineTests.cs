using Fibra.LanguageServer.Features;
using Fibra.LanguageServer.Protocol;

namespace Fibra.LanguageServer.Tests;

public class OutlineTests
{
    /// <summary>One line for each: how deep it is, its kind, name and detail.</summary>
    private static async Task ExpectOutline(string source, params string[] expected)
    {
        var workspace = await TestWorkspace.CreateAsync(source);
        var symbols = Of(workspace);
        Assert.Equal(expected, Lines(symbols, ""));
        foreach (var symbol in symbols) Assert.Equal(symbol.Name, workspace.File.Text.ToString(workspace.File.Text.ToSpan(symbol.SelectionRange)));
    }

    private static List<DocumentSymbol> Of(TestWorkspace workspace) =>
        Outline.Of(workspace.File.Text, workspace.File.Lowered.Syntax, workspace.Snapshot.ProjectOf(workspace.File).ParseOptions, default);

    private static IEnumerable<string> Lines(IEnumerable<DocumentSymbol> symbols, string indent) =>
        symbols.SelectMany(s => Lines(s.Children, indent + "  ").Prepend($"{indent}{s.Kind} {s.Name} {s.Detail}".TrimEnd()));

    [Fact]
    public Task Components_with_their_functions() => ExpectOutline(
        """
        using System.Text;
        namespace App.Pages;

        /// <summary>Counts.</summary>
        public Node Counter(string title,
            int start = 0) {
          if (start < 0) return<p>none</p>;
          void Add() {
            void Inner() { }
          }
          return (
            <button onClick={() => { void InMarkup() { } }}>{title}</button>
          );
        }

        Node List<T>(T item) => <p>
          text
        </p>;
        """,
        "Function Counter (string title, int start = 0)", "  Function Add ()", "    Function Inner ()", "Function List (T item)");

    [Fact]
    public Task Types_with_their_members() => ExpectOutline(
        """
        public sealed record Todo(int Id, string Text) { public bool IsDone { get; init; } }
        public enum Filter { All, Done }
        interface IStore { event Action Changed; }
        delegate void Report(string text);
        static class Hooks {
          const int Max = 3;
          static int a, b;
          static Hooks() { }
          public static Node UseIt(int x) { return <p/>; }
          extension(string text) { public int Size => 1; }
        }
        """,
        "Class Todo (int Id, string Text)", "  Property IsDone bool", "Enum Filter", "  EnumMember All", "  EnumMember Done",
        "Interface IStore", "  Event Changed Action", "Function Report (string text)",
        "Class Hooks", "  Constant Max int", "  Field a int", "  Field b int", "  Constructor Hooks ()", "  Method UseIt (int x)", "  Property Size int");

    [Theory]
    [InlineData("Node A() => <p>")]
    [InlineData("Node A() => <")]
    [InlineData("Node A() { return <p>{x</p>; }\nclass ")]
    public async Task Half_typed_code(string source) => Assert.Equal("A", Of(await TestWorkspace.CreateAsync(source))[0].Name);

    [Fact]
    public async Task A_range_covers_the_whole_component()
    {
        var workspace = await TestWorkspace.CreateAsync("class X;\n[|Node A() => <p>\n</p>;|]\n");
        workspace.ExpectMarked([(workspace.File.Path, workspace.File.Text.ToSpan(Of(workspace)[1].Range))]);
    }

    [Theory]
    [InlineData("", "Card", "Close", "CardList", "Page")]
    [InlineData("card", "Card", "CardList")]
    [InlineData("cl", "Close", "CardList")]
    [InlineData("xyz")]
    public async Task Search_in_all_files(string query, params string[] expected)
    {
        var workspace = await TestWorkspace.CreateAsync(
            ("A.csxm", "Node Card() { void Close() { } return <p/>; }\nNode CardList() => <p/>;"), ("Lib/B.csxm", "public Node Page() => <p/>;"), ("C.cs", "class CardData;"));
        var found = SymbolSearch.Find(workspace.Snapshot, query, default);
        Assert.Equal(expected, found.Select(s => s.Name));
        Assert.All(found, s => Assert.Equal(s.Name == "Close" ? "Card" : null, s.ContainerName));
    }

    [Fact]
    public async Task Search_after_a_change()
    {
        var workspace = await TestWorkspace.CreateAsync("Node Card() => <p/>;");
        Assert.Single(SymbolSearch.Find(workspace.Snapshot, "Card", default));
        await workspace.ChangeAsync("Test.csxm", "\nNode Tile() => <p/>;");
        Assert.Empty(SymbolSearch.Find(workspace.Snapshot, "Card", default));
        Assert.Equal(1, Assert.Single(SymbolSearch.Find(workspace.Snapshot, "Tile", default)).Location.Range.Start.Line);
    }
}
