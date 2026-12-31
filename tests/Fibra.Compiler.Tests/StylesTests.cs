using Fibra.Compiler.Css;
using Microsoft.CodeAnalysis;

namespace Fibra.Compiler.Tests;

public class StylesTests
{
    private static async Task<Harness.Result> CompileValid(Dictionary<string, string> files)
    {
        var result = await Harness.Compile(files);
        Assert.Empty(result.Diagnostics);
        return result;
    }

    private static Dictionary<string, string?> Constants(Harness.Result result, string type) =>
        result.Compilation.GetTypeByMetadataName(type)!.GetMembers().OfType<IFieldSymbol>().ToDictionary(f => f.Name, f => (string?)f.ConstantValue);

    [Fact]
    public async Task Each_class_name_is_a_constant_with_the_name_that_the_bundle_has()
    {
        const string css = ".TodoItem { &.is-done {} } .TodoItem .remove_button {} .md\\:flex {} .\\31 0 {} :global(.other) {}";
        var result = await CompileValid(new()
        {
            ["TodoItem.csxm"] = "Node TodoItem() => <li className={TodoItemStyles.TodoItem}/>;",
            ["TodoItem.module.css"] = css,
        });
        var suffix = CssFiles.Suffix("App", "TodoItem.module.css");
        Assert.Equal(new()
        {
            ["TodoItem"] = "TodoItem" + suffix, ["IsDone"] = "is-done" + suffix, ["RemoveButton"] = "remove_button" + suffix,
            ["MdFlex"] = "md:flex" + suffix, ["_10"] = "10" + suffix,
        }, Constants(result, "App.TodoItemStyles"));
        Assert.Equal(new CssModule(new CssModule(css).AddSuffix(suffix)).Classes.Select(c => c.Name).Distinct().Where(n => n != "other").Order(),
            Constants(result, "App.TodoItemStyles").Values.Order());
    }

    [Fact]
    public async Task Each_animation_is_a_constant_apart_from_the_classes()
    {
        var result = await CompileValid(new()
        {
            ["A.csxm"] = "Node A() => <p className={AStyles.Spin} style={new() { animationName = AStyles.Keyframes.Spin }}/>;",
            ["A.module.css"] = ".spin { animation: spin 1s, page 1s } @keyframes spin {} @keyframes fade-in {} @keyframes :global(shared) {}",
        });
        var suffix = CssFiles.Suffix("App", "A.module.css");
        Assert.Equal(new() { ["Spin"] = "spin" + suffix }, Constants(result, "App.AStyles"));
        Assert.Equal(new() { ["Spin"] = "spin" + suffix, ["FadeIn"] = "fade-in" + suffix }, Constants(result, "App.AStyles+Keyframes"));
    }

    [Fact]
    public async Task A_composed_class_has_the_names_of_all_its_parts()
    {
        var result = await CompileValid(new()
        {
            ["Pages/A.module.css"] = """
                .base {}
                .button { composes: base; composes: big from "../Shared/B.module.css", shadow from global }
                .primary { composes: button base }
                """,
            ["Shared/B.module.css"] = """.big { composes: text } .text { composes: base from "../pages/a.module.css" }""",
        });
        string A(string name) => name + CssFiles.Suffix("App", "Pages/A.module.css");
        string B(string name) => name + CssFiles.Suffix("App", "Shared/B.module.css");
        var button = $"{A("button")} {A("base")} {B("big")} {B("text")} shadow";
        Assert.Equal(new() { ["Base"] = A("base"), ["Button"] = button, ["Primary"] = $"{A("primary")} {button}" }, Constants(result, "App.Pages.AStyles"));
    }

    [Theory]
    [InlineData(".a { composes: b }", "CSX0404", 15, 16)]
    [InlineData(".a { composes: x from './None.module.css' }", "CSX0404", 22, 41)]
    [InlineData(".a { composes: x from './Site.css' }", "CSX0404", 22, 34)]
    [InlineData(".a { composes: x from './Other.module.css' }", "CSX0404", 15, 16)]
    [InlineData(".a.b { composes: a }", "CSX0405", 7, 15)]
    [InlineData(".a { composes: a }", "CSX0406", 15, 16)]
    [InlineData(".a { composes: b } .b { composes: other from './Other.module.css' }", "CSX0406", 15, 16)]
    public async Task Mistakes_in_composes_are_reported(string css, string id, int start, int end)
    {
        var result = await Harness.Compile(new() { ["A.module.css"] = css, ["Site.css"] = ".x {}", ["Other.module.css"] = ".other { composes: a from './A.module.css' }" });
        var error = result.Diagnostics.First(d => d.Location.GetLineSpan().Path == "/app/A.module.css");
        var span = error.Location.GetLineSpan();
        Assert.Equal((id, start, end), (error.Id, span.StartLinePosition.Character, span.EndLinePosition.Character));
    }

    [Fact]
    public async Task Without_keyframes_a_class_can_have_that_name()
    {
        var result = await CompileValid(new() { ["A.module.css"] = ".keyframes { animation: page 1s }" });
        Assert.Equal(["Keyframes"], Constants(result, "App.AStyles").Keys);
    }

    [Fact]
    public async Task The_folder_is_the_namespace_and_the_file_name_the_class()
    {
        var result = await CompileValid(new()
        {
            ["A.csxm"] = "using styles = App.Pages.DatePickerStyles;\nNode A() => <p className={styles.Open}/>;",
            ["Pages/date-picker.module.css"] = ".open {}",
        });
        Assert.StartsWith("open_", Constants(result, "App.Pages.DatePickerStyles")["Open"]);
    }

    [Fact]
    public async Task Names_of_object_members_and_files_without_classes_are_fine() =>
        await CompileValid(new() { ["A.module.css"] = ".equals, .to-string {}", ["B.module.css"] = "", ["C.css"] = ".not-a-module {}" });

    [Fact]
    public async Task A_misspelled_class_is_an_error()
    {
        var result = await Harness.Compile(new() { ["A.csxm"] = "Node A() => <p className={AStyles.Opne}/>;", ["A.module.css"] = ".open {}" });
        Assert.Equal("CS0117", Assert.Single(result.Diagnostics).Id);
    }

    [Theory]
    [InlineData(".is-done {}\n.isDone {}", "CSX0401", 1, 1, 7)]
    [InlineData(".a-styles {}", "CSX0401", 0, 1, 9)]
    [InlineData("@keyframes fade-in {}\n@keyframes fadeIn {}", "CSX0401", 1, 11, 17)]
    [InlineData("@keyframes keyframes {}", "CSX0401", 0, 11, 20)]
    [InlineData("@keyframes a {}\n.keyframes {}", "CSX0401", 1, 1, 10)]
    [InlineData(".x {}\n:global .y {}", "CSX0402", 1, 0, 7)]
    [InlineData("@keyframes :global x {}", "CSX0402", 0, 11, 18)]
    public async Task Mistakes_are_reported_where_they_are(string css, string id, int line, int start, int end)
    {
        var error = Assert.Single((await Harness.Compile(new() { ["A.module.css"] = css })).Diagnostics);
        var span = error.Location.GetLineSpan();
        Assert.Equal((id, "/app/A.module.css", line, start, end),
            (error.Id, span.Path, span.StartLinePosition.Line, span.StartLinePosition.Character, span.EndLinePosition.Character));
    }
}
