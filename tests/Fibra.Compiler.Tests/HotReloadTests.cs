using Microsoft.CodeAnalysis;

namespace Fibra.Compiler.Tests;

/// <summary>What the generated code has for hot reload (spec 6.5).</summary>
public class HotReloadTests
{
    private static async Task<string> Generate(string file, Dictionary<string, string> files, bool signaturesOnly = false)
    {
        var result = await Harness.Compile(files, signaturesOnly);
        Assert.Empty(result.Diagnostics);
        return string.Concat(result.Compilation.SyntaxTrees.Where(tree => tree.FilePath.EndsWith(file + ".g.cs")).Select(tree => tree.ToString()));
    }

    private static async Task<string> SignatureOf(string body)
    {
        var code = await Generate("A.csxm", new() { ["A.csxm"] = $"Node A() {{ {body} }}" });
        return code.Split('\n').Single(line => line.Contains(".HookSignature => ")).Split(" => ")[1].TrimEnd(';');
    }

    [Theory]
    [InlineData("return null;", "")]
    [InlineData("var (a, setA) = UseState(1); return a;", "var ( a , setA ) = UseState(1)")]
    [InlineData("var x = UseRef(1); UseEffect(() => { }, [x]); return null;", "x = UseRef(); UseEffect()")]
    [InlineData("var (a, act) = UseReducer((int s, int n) => s + n, 5); return a;", "var ( a , act ) = UseReducer(5)")]
    [InlineData("return <p>{UseId()}</p>;", "UseId()")]
    public async Task The_signature_lists_the_hooks(string body, string signature) => Assert.Equal($"\"{signature}\"", await SignatureOf(body));

    [Fact]
    public async Task Formatting_and_other_code_leave_the_signature_alone() => Assert.Equal(
        await SignatureOf("var (a, setA) = UseState(1); return a;"),
        await SignatureOf("var (a,\n setA) = UseState( /* one */ 1 ); return a + 1;"));

    [Fact]
    public async Task Another_prop_changes_the_code_that_uses_the_component()
    {
        static Task<string> Use(string parameters) => Generate("A.csxm", new()
        {
            ["A.csxm"] = "Node A() => <B text=\"x\"/>;\nNode Other() => <p/>;",
            ["B.csxm"] = $"Node B({parameters}) => <p>{{text}}</p>;",
        });
        var before = await Use("string text");
        Assert.Contains("[global::Fibra.Uses(\"B(string text)\")]", before);
        Assert.Single(before.Split('\n'), line => line.Contains("Fibra.Uses"));
        Assert.NotEqual(before, await Use("string text, int size = 3"));
    }

    /// <summary>.NET crashes when a stack trace has a hidden method that was added since the start.</summary>
    [Fact]
    public async Task Render_is_not_hidden()
    {
        var code = await Generate("A.csxm", new() { ["A.csxm"] = "Node A() => <p/>;" });
        Assert.Matches(@"#line default\npublic static [^\n]+ Render\([^\n]+\n#line hidden\n", code.Replace("\r", ""));
    }

    [Fact]
    public async Task The_props_of_library_components_are_in_a_constant() => Assert.Contains(
        "private const string __Parameters = \"(string text, int size?=)\";",
        await Generate("B.csxm", new() { ["B.csxm"] = "public Node B(string text, int size = 3) => <p>{text}{size}</p>;" }));

    [Fact]
    public async Task Css_files_are_in_the_code_as_the_bundle_has_them()
    {
        Dictionary<string, string> files = new() { ["Ui/A.module.css"] = ".a { top: 0 }", ["B.css"] = ".b { top: 1px }" };
        var module = await Generate("A.module.css", files);
        Assert.Contains("Stylesheet(\"Ui/A.module.css\")", module);
        Assert.Matches(@"Css => ""\.a_\w{6} \{ top: 0 \}""", module);
        Assert.Contains("Css => \".b { top: 1px }\"", await Generate("B.css", files));
        Assert.DoesNotContain("Stylesheet", await Generate("A.module.css", files, signaturesOnly: true));
    }
}
