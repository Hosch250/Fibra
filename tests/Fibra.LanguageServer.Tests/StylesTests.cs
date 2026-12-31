using System.Text.Json;
using Fibra.LanguageServer.Features;
using Fibra.LanguageServer.Protocol;
using Fibra.LanguageServer.Workspaces;
using Microsoft.CodeAnalysis.Text;

namespace Fibra.LanguageServer.Tests;

public class StylesTests
{
    [Fact]
    public async Task Class_names_are_offered_and_follow_the_css_file()
    {
        var workspace = await TestWorkspace.CreateAsync(
            ("Card.csxm", "Node Card() => <p className={CardStyles.$$}/>;"), ("Card.module.css", ".Card { .is-open {} }"));
        Assert.Equal(["Card", "IsOpen"], await ConstantsAsync(workspace));

        await workspace.ChangeAsync("Card.module.css", ".Card { .is-closed {} }");
        Assert.Equal(["Card", "IsClosed"], await ConstantsAsync(workspace));
    }

    [Fact]
    public async Task A_class_that_the_css_file_lost_is_an_error()
    {
        var workspace = await TestWorkspace.CreateAsync(("Card.csxm", "Node Card() => <p className={CardStyles.Card}/>;"), ("Card.module.css", ".Card {}"));
        Assert.Empty(await workspace.DiagnosticsAsync());
        await workspace.ChangeAsync("Card.module.css", "");
        Assert.StartsWith("CS0117 'Card'", Assert.Single(await workspace.DiagnosticsAsync()));
    }

    [Theory]
    [InlineData("Node Card() => <p className={CardStyles.IsO$$pen}/>;", ".Card { &.[|is-open|] {} }\n.is-open {}")]
    [InlineData("Node Card() => <p className={$\"{CardStyles.Card} {CardStyles.Md$$Flex}\"}/>;", "/* .md\\:flex */ .Card, .[|md\\:flex|] {}")]
    [InlineData("Node Card() => <p className={Card$$Styles.Card}/>;", "[||]/* Cards */ .Card {}")]
    [InlineData("using styles = App.CardStyles;\nNode Card() => <p className={styles.Ca$$rd}/>;", ".[|Card|] {}")]
    [InlineData("Node Card() => <p title={CardStyles.Keyframes.Sp$$in}/>;", ".spin { animation: spin 1s } @keyframes [|spin|] {}")]
    [InlineData("Node Card() => <p title={CardStyles.Sp$$in}/>;", "@keyframes spin {} .[|spin|] { animation: spin 1s }")]
    [InlineData("Node Card() => <p title={CardStyles.Key$$frames.Spin}/>;", "[||]@keyframes spin {}")]
    public async Task Definition_is_in_the_css_file(string source, string css)
    {
        var workspace = await TestWorkspace.CreateAsync(("Card.csxm", source), ("Card.module.css", css), ("Other.module.css", ".Card, .is-open {}"));
        workspace.ExpectMarked(await DefinitionsAsync(workspace));
    }

    [Fact]
    public async Task Definition_follows_an_edit_of_the_css_file()
    {
        var workspace = await TestWorkspace.CreateAsync(("Card.csxm", "Node Card() => <p className={CardStyles.Ca$$rd}/>;"), ("Card.module.css", ".Card {}"));
        await workspace.ChangeAsync("Card.module.css", "p {}\n.[|Card|] {}");
        workspace.ExpectMarked(await DefinitionsAsync(workspace));
    }

    private const string Card = "Node Card() => <p className={$\"{CardStyles.IsO$$pen} {CardStyles.Wide}\"}/>;\n";
    private const string Page = "using s = App.CardStyles;\nNode Page() => <b className={s.IsOpen} title=\"IsOpen\"/>;\n";
    private const string Css = ".Card { &.is-open {} }\n.wide.is-open, :global(.is-open), .is-opened {} /* .is-open */";

    /// <summary>What the constant is renamed to, the constant after that, and the class.</summary>
    [Theory]
    [InlineData("IsShown", "IsShown", "is-shown")]
    [InlineData("IsMd2Shown", "IsMd2Shown", "is-md2-shown")]
    [InlineData("is-shown", "IsShown", "is-shown")]
    [InlineData("isShown", "IsShown", "isShown")]
    [InlineData("IsHTML", "IsHTML", "IsHTML")]
    [InlineData("isOpen", "IsOpen", "isOpen")]
    public async Task Renaming_a_constant_renames_the_class(string newName, string constant, string className)
    {
        var workspace = await TestWorkspace.CreateAsync(("Card.csxm", Card), ("Page.csxm", Page), ("Card.module.css", Css));
        Assert.Equal("IsOpen", (await Rename.PrepareAsync(workspace.Snapshot, workspace.File, workspace.Caret, default))!.Placeholder);
        ExpectRenamed(await workspace.RenameAsync(newName), constant, className);
    }

    [Theory]
    [InlineData("is-shown", "IsShown")]
    [InlineData(".is-shown", "IsShown")]
    [InlineData("IsShown", "IsShown")]
    [InlineData("isOpen", "IsOpen")]
    public async Task Renaming_a_class_renames_the_constant(string newName, string constant)
    {
        var workspace = await TestWorkspace.CreateAsync(("Card.csxm", Card), ("Page.csxm", Page), ("Card.module.css", Css));
        var (file, position) = (await CssAsync(workspace), Css.IndexOf("open"));
        Assert.Null(await StylesRename.FromCssAsync(workspace.Snapshot, file, 8, newName, default));
        ExpectRenamed(await workspace.ApplyAsync((await StylesRename.FromCssAsync(workspace.Snapshot, file, position, newName, default))!), constant, newName.TrimStart('.'));
    }

    [Theory]
    [InlineData(".[|is-o$$pen|] {}", "is-open")]
    [InlineData(".x { animation: [|sp$$in|] 1s } @keyframes spin {}", "spin")]
    [InlineData(".x { col$$or: red }", null)]
    [InlineData(":global(.is-o$$pen) {}", null)]
    public async Task A_rename_in_the_css_file_starts_with_the_name_at_the_caret(string css, string? name)
    {
        var (text, caret, spans) = TestWorkspace.ReadMarks(css);
        var workspace = await TestWorkspace.CreateAsync(("Card.csxm", "Node Card() => <p/>;"), ("Card.module.css", text));
        var found = await OtherFiles.PrepareRenameAsync(workspace.Snapshot, TestWorkspace.FullPath("Card.module.css"), new(0, caret!.Value), default);
        Assert.Equal(name, found?.Placeholder);
        if (name is not null) Assert.Equal(new(new(0, spans[0].Start), new(0, spans[0].End)), found!.Range);
    }

    /// <summary>C# isn't touched when the constant stays the same.</summary>
    private static void ExpectRenamed(Dictionary<string, string> files, string constant, string className)
    {
        Assert.Equal($".Card {{ &.{className} {{}} }}\n.wide.{className}, :global(.is-open), .is-opened {{}} /* .is-open */", files["Card.module.css"]);
        Assert.Equal(constant == "IsOpen" ? 1 : 3, files.Count);
        if (files.Count == 1) return;
        Assert.Equal(Card.Replace("$$", "").Replace("IsOpen", constant), files["Card.csxm"]);
        Assert.Equal(Page.Replace("s.IsOpen", "s." + constant), files["Page.csxm"]);
    }

    [Theory]
    [InlineData("is_open", "", "IsShown", "is_shown")]
    [InlineData("isOpen", "", "IsShown", "isShown")]
    [InlineData("IsOpen", "", "IsShown", "IsShown")]
    [InlineData("open", "", "IsShown", "is-shown")]
    [InlineData("md\\:open", "", "IsShown", "is-shown")]
    [InlineData("open", ".Card {}", "Card", "'.Card' already has the constant 'Card'.")]
    [InlineData("open", "", "CardStyles", "The constant of '.card-styles' would have the name of its class, 'CardStyles'.")]
    [InlineData("open", "", "a b", "'a b' isn't a valid class name.")]
    [InlineData("open", "", "1a", "'1a' isn't a valid class name.")]
    [InlineData("open", "", "", "'' isn't a valid class name.")]
    public async Task The_new_class_name_is_written_like_the_old_one(string className, string rest, string newName, string expected)
    {
        var constant = Fibra.Compiler.Css.StylesWriter.ConstantName(className.Replace("\\", ""));
        var workspace = await TestWorkspace.CreateAsync(("Card.csxm", $"Node Card() => <p className={{CardStyles.{constant}$$}}/>;"), ("Card.module.css", $".{className} {{}} {rest}"));
        if (expected.Contains('\'')) Assert.Equal(expected, (await Assert.ThrowsAsync<ArgumentException>(() => workspace.RenameAsync(newName))).Message);
        else Assert.Equal($".{expected} {{}} {rest}", (await workspace.RenameAsync(newName))["Card.module.css"]);
    }

    /// <summary>Two names for one constant are an error, and renaming one is how to correct it. The constant belongs to the first.</summary>
    [Fact]
    public async Task Renaming_a_class_without_a_constant_leaves_the_code_alone()
    {
        const string css = ".is-open {} .isOpen {}";
        var workspace = await TestWorkspace.CreateAsync(("Card.csxm", "Node Card() => <p className={CardStyles.IsOpen}/>;"), ("Card.module.css", css));
        var edit = await StylesRename.FromCssAsync(workspace.Snapshot, await CssAsync(workspace), css.IndexOf("isOpen"), "is-shown", default);
        Assert.Equal(".is-open {} .is-shown {}", Assert.Single(await workspace.ApplyAsync(edit!)).Value);
    }

    /// <summary>Each of the projects has constants of its own for the file.</summary>
    [Fact]
    public async Task Renaming_covers_every_project_that_has_the_file()
    {
        var workspace = await TestWorkspace.CreateAsync(("Card.csxm", "Node Card() => <p className={CardStyles.IsO$$pen}/>;"), ("Lib/LibCard.csxm", "Node LibCard() => <p className={Lib.CardStyles.IsOpen}/>;"),
            ("Card.module.css", ".is-open {}"));
        await workspace.LinkAsync("Card.module.css");
        Assert.Empty(await workspace.DiagnosticsAsync());
        var fromCss = await StylesRename.FromCssAsync(workspace.Snapshot, await CssAsync(workspace), 3, "is-shown", default);
        foreach (var files in new[] { await workspace.RenameAsync("IsShown"), await workspace.ApplyAsync(fromCss!) })
            Assert.Equal(["Node Card() => <p className={CardStyles.IsShown}/>;", ".is-shown {}", "Node LibCard() => <p className={Lib.CardStyles.IsShown}/>;"],
                files.OrderBy(file => file.Key, StringComparer.Ordinal).Select(file => file.Value));
    }

    private const string Spinner = ".spin { animation: spin 1s, 'spin' 2s } @keyframes spin {} :global(.x) { animation-name: :global(spin) }";

    /// <summary>The class has the same name, and keeps it.</summary>
    [Fact]
    public async Task Renaming_an_animation_works_from_both_sides()
    {
        const string source = "Node Card() => <p className={CardStyles.Spin} title={CardStyles.Keyframes.Spin}/>;";
        var workspace = await TestWorkspace.CreateAsync(("Card.csxm", source.Replace("frames.Sp", "frames.Sp$$")), ("Card.module.css", Spinner));
        Assert.Empty(await workspace.DiagnosticsAsync());
        var file = await CssAsync(workspace);
        foreach (var place in new[] { "spin 1s", "spin' 2s", "spin {} " })
            Expect(await workspace.ApplyAsync((await StylesRename.FromCssAsync(workspace.Snapshot, file, Spinner.IndexOf(place), "turn-round", default))!));
        Expect(await workspace.RenameAsync("turn-round"));

        static void Expect(Dictionary<string, string> files)
        {
            Assert.Equal(".spin { animation: turn-round 1s, 'turn-round' 2s } @keyframes turn-round {} :global(.x) { animation-name: :global(spin) }", files["Card.module.css"]);
            Assert.Equal(source.Replace("Keyframes.Spin", "Keyframes.TurnRound"), files["Card.csxm"]);
        }
    }

    [Theory]
    [InlineData("fade", "'@keyframes fade' already has the constant 'Fade'.")]
    [InlineData("Keyframes", "The constant of '@keyframes keyframes' would have the name of its class, 'CardStyles.Keyframes'.")]
    [InlineData("a b", "'a b' isn't a valid name for @keyframes.")]
    [InlineData("Reverse", "'reverse' has another meaning in 'animation'.")]
    [InlineData("inherit", "'inherit' has another meaning in 'animation'.")]
    [InlineData("page", "The file already uses an animation 'page' from elsewhere.")]
    public async Task Some_names_are_not_for_animations(string newName, string expected)
    {
        var workspace = await TestWorkspace.CreateAsync(("Card.csxm", "Node Card() => <p title={CardStyles.Keyframes.Spin$$}/>;"), ("Card.module.css", Spinner + "@keyframes fade {} .x { animation: page 1s }"));
        Assert.Equal(expected, (await Assert.ThrowsAsync<ArgumentException>(() => workspace.RenameAsync(newName))).Message);
    }

    [Fact]
    public async Task Uses_of_an_animation_are_not_those_of_the_class()
    {
        var workspace = await TestWorkspace.CreateAsync(
            ("Card.csxm", "Node Card() => <p className={CardStyles.Spin} title={CardStyles.Keyframes.[|Sp$$in|]}/>;"), ("Card.module.css", Spinner));
        workspace.ExpectMarked((await StylesFeatures.UsesElsewhereAsync(workspace.Snapshot, await CssAsync(workspace), Spinner.IndexOf("spin 1s"), default)).Select(d => (d.Path, d.Span)));
        var constant = await SymbolFinding.FindAsync(workspace.Snapshot, workspace.File, workspace.Caret, default);
        Assert.Equal(["19-23", "29-33", "51-55"], (await StylesFeatures.UsesInCssAsync(workspace.Snapshot, constant!, default)).Select(use => $"{use.Span.Start}-{use.Span.End}").Order());
    }

    [Theory]
    [InlineData("{}", "")]
    [InlineData("""{"workspace":{"didChangeWatchedFiles":{"dynamicRegistration":true}}}""", "workspace/didChangeWatchedFiles")]
    [InlineData("""{"textDocument":{"rename":{"dynamicRegistration":true}}}""", "")]
    [InlineData("""{"textDocument":{"synchronization":{"dynamicRegistration":true},"rename":{"dynamicRegistration":true},"references":{},"definition":{"dynamicRegistration":true}}}""",
        "textDocument/didOpen textDocument/didChange textDocument/didClose textDocument/rename textDocument/definition")]
    public void The_server_asks_for_css_files_only_if_the_editor_can_do_that(string capabilities, string methods)
    {
        var registrations = OtherFiles.Registrations(JsonSerializer.Deserialize<ClientCapabilities>(capabilities, JsonSerializerOptions.Web));
        Assert.Equal(methods, string.Join(' ', registrations.Select(r => JsonSerializer.SerializeToElement(r).GetProperty("method").GetString())));
    }

    [Theory]
    [InlineData("Card$$Styles.Card")]
    [InlineData("CardStyles.Key$$frames.Spin")]
    public async Task The_classes_with_the_constants_cannot_be_renamed(string value)
    {
        var workspace = await TestWorkspace.CreateAsync(("Card.csxm", $"Node Card() => <p className={{{value}}}/>;"), ("Card.module.css", ".Card {} @keyframes spin {}"));
        Assert.Null(await Rename.PrepareAsync(workspace.Snapshot, workspace.File, workspace.Caret, default));
    }

    [Fact]
    public async Task Uses_are_found_from_both_sides()
    {
        var workspace = await TestWorkspace.CreateAsync(
            ("Card.csxm", "Node Card() => <p className={CardStyles.[|IsO$$pen|]}/>;"), ("Page.csxm", "Node Page() => <b className={CardStyles.[|IsOpen|]}/>;"),
            ("Card.module.css", ".Card { &.is-open {} } .is-open {}"));
        workspace.ExpectMarked((await StylesFeatures.UsesElsewhereAsync(workspace.Snapshot, await CssAsync(workspace), 12, default)).Select(d => (d.Path, d.Span)));

        var constant = await SymbolFinding.FindAsync(workspace.Snapshot, workspace.File, workspace.Caret, default);
        Assert.Equal(["10-17", "24-31"], (await StylesFeatures.UsesInCssAsync(workspace.Snapshot, constant!, default)).Select(use => $"{use.Span.Start}-{use.Span.End}"));
    }

    [Fact]
    public async Task Errors_in_a_css_file_are_found()
    {
        var workspace = await TestWorkspace.CreateAsync(("Card.csxm", "Node Card() => <p/>;"), ("Card.module.css", ".Card {}\n.is-open {}\n:global .x, .isOpen {}"));
        Assert.Equal(["CSX0402 2:0-2:7", "CSX0401 2:13-2:19"], await DiagnosedAsync(workspace));
        await workspace.ChangeAsync("Card.module.css", ".Card {}");
        Assert.Empty(await DiagnosedAsync(workspace));
    }

    [Fact]
    public async Task Missing_files_in_urls_are_found()
    {
        var workspace = await TestWorkspace.CreateAsync(("Card.csxm", "Node Card() => <p/>;"), ("Card.module.css", ".Card { background: url(#a) url(/b.png) }\n.x { mask: url( \"none.png\" ) }"));
        Assert.Equal(["CSX0403 1:11-1:28"], await DiagnosedAsync(workspace));
    }

    private const string Composing = ".big { composes: base wide from './Ui/Base.module.css' } .huge { composes: big }", Base = ".wide {} .base { composes: wide }";

    private static Task<TestWorkspace> ComposeAsync() => TestWorkspace.CreateAsync(
        ("Card.csxm", "using App.Ui;\nNode Card() => <p className={BaseStyles.Wi$$de} title={CardStyles.Big}/>;"), ("Card.module.css", Composing), ("Ui/Base.module.css", Base));

    [Fact]
    public async Task Composed_classes_are_renamed_everywhere()
    {
        var workspace = await ComposeAsync();
        Assert.Empty(await workspace.DiagnosticsAsync());
        Assert.Empty(await DiagnosedAsync(workspace));
        var fromCss = await StylesRename.FromCssAsync(workspace.Snapshot, await CssAsync(workspace), Composing.IndexOf("wide"), "full", default);
        foreach (var files in new[] { await workspace.RenameAsync("Full"), await workspace.ApplyAsync(fromCss!) })
        {
            Assert.Equal(3, files.Count);
            Assert.Equal(Composing.Replace("wide", "full"), files["Card.module.css"]);
            Assert.Equal(".full {} .base { composes: full }", files["Base.module.css"]);
            Assert.Contains("BaseStyles.Full}", files["Card.csxm"]);
        }
    }

    [Theory]
    [InlineData("wide", "Base.module.css 1-5, Base.module.css 27-31, Card.csxm 54-58, Card.module.css 22-26", "Base.module.css 1")]
    [InlineData("big }", "Card.csxm 78-81, Card.module.css 1-4, Card.module.css 75-78", "Card.module.css 1")]
    [InlineData("./Ui", "", "Base.module.css 0")]
    [InlineData("huge", "", "")]
    public async Task What_is_composed_can_be_found(string at, string uses, string definition)
    {
        var workspace = await ComposeAsync();
        var (file, position) = (await CssAsync(workspace), Composing.IndexOf(at));
        var found = await StylesFeatures.UsesElsewhereAsync(workspace.Snapshot, file, position, default);
        Assert.Equal(uses, string.Join(", ", found.Select(use => $"{Path.GetFileName(use.Path)} {use.Span.Start}-{use.Span.End}").Order(StringComparer.Ordinal)));
        var composed = await StylesFeatures.ComposedAsync(workspace.Snapshot, file, position, default);
        Assert.Equal(definition, composed is null ? "" : $"{Path.GetFileName(composed.Path)} {composed.Span.Start}");
    }

    [Fact]
    public async Task Errors_in_composes_follow_edits_of_the_other_file()
    {
        var workspace = await ComposeAsync();
        await workspace.ChangeAsync("Ui/Base.module.css", ".base {}");
        Assert.Equal(["CSX0404 0:22-0:26"], await DiagnosedAsync(workspace));
    }

    private static async Task<IEnumerable<string>> DiagnosedAsync(TestWorkspace workspace) => (await StylesFeatures.DiagnoseAsync(workspace.Snapshot, await CssAsync(workspace), default))
        .Select(d => $"{d.Code} {d.Range.Start.Line}:{d.Range.Start.Character}-{d.Range.End.Line}:{d.Range.End.Character}");

    private static async Task<StylesFile> CssAsync(TestWorkspace workspace)
    {
        var file = await StylesFile.FindAsync(workspace.Snapshot, TestWorkspace.FullPath("Card.module.css"), default);
        Assert.Contains((await StylesFile.AllAsync(workspace.Snapshot, default)).Select(f => f.Path), path => path == file!.Path);
        return file!;
    }

    private static async Task<IEnumerable<(string, TextSpan)>> DefinitionsAsync(TestWorkspace workspace)
    {
        var symbol = await SymbolFinding.FindAsync(workspace.Snapshot, workspace.File, workspace.Caret, default);
        return (await SymbolFinding.DefinitionsAsync(workspace.Snapshot, symbol!, default)).Select(d => (d.Path, d.Span));
    }

    private static async Task<IEnumerable<string>> ConstantsAsync(TestWorkspace workspace) =>
        (await workspace.CompleteAsync('.')).Select(item => item.Label).Where(label => label is not ("Equals" or "ReferenceEquals")).Order();
}
