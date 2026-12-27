using Fibra.LanguageServer.Features;
using Fibra.LanguageServer.Protocol;

namespace Fibra.LanguageServer.Tests;

public class SignatureHelpTests
{
    private const string Texts = """
        public static class Texts {
          /// <summary>Repeats <paramref name="text"/>, see <see cref="System.String.Trim()"/>.</summary>
          /// <param name="count">How often.</param>
          public static string Repeat(string text, int count = 2) => "";
          public static string Join(params string[] parts) => "";
          public static T Pick<T>(this List<T> items, T other) => other;
          public static int Over() => 0;
          public static int Over(int a) => 0;
          public static int Over(int a, string b) => 0;
        }
        public class Shape { public Shape(int width) { } protected Shape(string hidden) { } }
        public class Box(int side) : Shape(side);
        """;

    private static async Task<SignatureHelp?> GetAsync(string source)
    {
        var workspace = await TestWorkspace.CreateAsync(("Test.csxm", source), ("Texts.cs", Texts));
        return await SignatureHelper.GetAsync(workspace.Snapshot, workspace.File, workspace.Caret, default);
    }

    /// <param name="expected">The active signature, with the active parameter in brackets.</param>
    [Theory]
    [InlineData("Node A() => <p>{Texts.Repeat($$)}</p>;", "string Repeat([string text], int count = 2)")]
    [InlineData("Node A() => <p>{Texts.Repeat(\"a\", $$)}</p>;", "string Repeat(string text, [int count = 2])")]
    [InlineData("Node A() => <p>{Texts.Repeat(count: $$)}</p>;", "string Repeat(string text, [int count = 2])")]
    [InlineData("Node A() => <p>{Texts.Repeat($$}</p>;", "string Repeat([string text], int count = 2)")]
    [InlineData("Node A() { var x = Texts.Repeat(\"a\", $$\n  return <p/>; }", "string Repeat(string text, [int count = 2])")]
    [InlineData("Node A() => <p title={Texts.Join(\"a\", \"b\", $$)}/>;", "string Join([params string[] parts])")]
    [InlineData("Node A(List<int> all) => <p>{all.Pick($$)}</p>;", "int Pick<int>([int other])")]
    [InlineData("Node A(Action<int, string> go) => <p onClick={() => go(1, $$)}/>;", "void Action<int, string>(int arg1, [string arg2])")]
    [InlineData("Node A() { Shape x = new($$); return <p/>; }", "Shape([int width])")]
    [InlineData("Node A() { var x = new Shape($$); return <p/>; }", "Shape([int width])")]
    [InlineData("class Mine(int x) : Shape($$);", "Shape([int width])")]
    [InlineData("class Mine : Shape { Mine() : base($$) { } }", "Shape([int width])")]
    [InlineData("Node A() => <p>{Texts.Repeat(Texts.Join($$))}</p>;", "string Join([params string[] parts])")]
    [InlineData("Node A() => <p>{Texts.Repeat(Texts.Join(), $$)}</p>;", "string Repeat(string text, [int count = 2])")]
    [InlineData("Node A() { void Go(int x) { } Go($$); return <p/>; }", "void Go([int x])")]
    [InlineData("Node A(int size) { var (n, setN) = UseState(0); setN($$); return <p/>; }", "void Setter<int>([int value])")]
    public async Task Call(string source, string expected)
    {
        var help = await GetAsync(source);
        Assert.NotNull(help);
        var signature = help.Signatures[help.ActiveSignature];
        Assert.Equal(help.ActiveParameter, signature.ActiveParameter);
        var parameter = signature.Parameters[help.ActiveParameter].Label;
        Assert.Equal(expected, signature.Label.Replace(parameter, $"[{parameter}]"));
    }

    [Theory]
    [InlineData("Node Card(int x) => <p/>;\nNode A() => <Card x={$$1}/>;")]
    [InlineData("Node A() => <p>{Texts.Join()$$}</p>;")]
    [InlineData("Node A() { Task.Run(() => { $$ }); return <p/>; }")]
    [InlineData("Node A($$) => <p/>;")]
    [InlineData("Node A() => <p>te$$xt</p>;")]
    [InlineData("Node A() => <p>{Missing($$)}</p>;")]
    public async Task Not_in_a_call(string source) => Assert.Null(await GetAsync(source));

    [Theory]
    [InlineData("$$", 0, 0)]
    [InlineData("1$$", 1, 0)]
    [InlineData("1, $$", 2, 1)]
    [InlineData("1, \"a\", $$", 0, 0)]
    public async Task Overloads(string arguments, int signature, int parameter)
    {
        var help = await GetAsync($"Node A() => <p>{{Texts.Over({arguments})}}</p>;");
        Assert.Equal(["int Over()", "int Over(int a)", "int Over(int a, string b)"], help!.Signatures.Select(s => s.Label));
        Assert.Equal((signature, parameter), (help.ActiveSignature, help.ActiveParameter));
    }

    [Fact]
    public async Task Comments()
    {
        var help = await GetAsync("Node A() => <p>{Texts.Repeat($$)}</p>;");
        var signature = Assert.Single(help!.Signatures);
        Assert.Equal("Repeats text, see Trim.", signature.Documentation!.Value);
        Assert.Equal([null, "How often."], signature.Parameters.Select(p => p.Documentation?.Value));
    }
}
