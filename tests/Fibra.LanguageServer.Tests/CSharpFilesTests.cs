using Fibra.LanguageServer.Features;

namespace Fibra.LanguageServer.Tests;

/// <summary>Requests that start in a .cs file.</summary>
public class CSharpFilesTests
{
    private const string Todos = "namespace App;\npublic record Todo(string Title)\n{\n    public bool IsDone { get; init; }\n}\n";
    private const string Card = "Node Card(string title) => <p>{title}</p>;";

    private static Task<TestWorkspace> CreateAsync(string code, string csxm) => TestWorkspace.CreateAsync(("Test.csxm", csxm), ("Code.cs", code));

    private static async Task ExpectRename(string newName, string code, string csxm, string codeAfter, string csxmAfter)
    {
        var workspace = await CreateAsync(code, csxm);
        Assert.NotNull(await workspace.AtCaretAsync(CSharpFiles.PrepareRenameAsync));
        var changed = await workspace.ApplyAsync((await RenameAsync(workspace, newName))!);
        Assert.Equal(csxmAfter, changed["Test.csxm"]);
        Assert.Equal(codeAfter, changed["Code.cs"]);
    }

    private static Task<Protocol.WorkspaceEdit?> RenameAsync(TestWorkspace workspace, string newName) =>
        workspace.AtCaretAsync((snapshot, path, position, cancel) => CSharpFiles.RenameAsync(snapshot, path, position, newName, cancel));

    [Theory]
    [InlineData("namespace App;\npublic record Todo(string Ti$$tle);", "Node A(Todo todo) => <p title={todo.[|Title|]}>{todo.[|Title|]}</p>;")]
    [InlineData("namespace App;\nclass Page { Node Show() => $$Card.Create(\"x\"); }", "Node [|Card|](string title) => <p>{title}</p>;\nNode A() => <[|Card|] title=\"a\"/>;")]
    [InlineData("namespace App;\nstatic class Hooks { public static int Use$$Count() => UseMemo(() => 1, []); }", "Node A() => <p>{Hooks.[|UseCount|]()}</p>;")]
    [InlineData("namespace App;\nstatic class Text { public static string Short$$(this string text) => text; }", "Node A(string s) => <p>{s.[|Short|]()}</p>;")]
    public async Task References_are_those_that_the_CSharp_support_misses(string code, string csxm)
    {
        var workspace = await CreateAsync(code, csxm);
        workspace.ExpectMarked((await workspace.AtCaretAsync((snapshot, path, position, cancel) =>
            CSharpFiles.ReferencesAsync(snapshot, path, position, true, cancel))).Select(d => (d.Path, d.Span)));
    }

    [Fact]
    public Task Renames_a_property() => ExpectRename("Completed", Todos.Replace("IsDone", "Is$$Done"),
        "Node A(Todo todo) => <p>{(todo with { IsDone = true }).IsDone}</p>;", Todos.Replace("IsDone", "Completed"), "Node A(Todo todo) => <p>{(todo with { Completed = true }).Completed}</p>;");

    [Fact]
    public Task Renames_a_property_of_a_record_with_its_parameter() => ExpectRename("Text", Todos.Replace("Title", "Ti$$tle") + "class B { Todo A = new(Title: \"\"); }",
        "Node A() => <p>{new Todo(Title: \"a\").Title}</p>;", Todos.Replace("Title", "Text") + "class B { Todo A = new(Text: \"\"); }", "Node A() => <p>{new Todo(Text: \"a\").Text}</p>;");

    [Theory]
    [InlineData("record Todo(int I$$d, string Text) { public static bool Is(object o) => o is Todo(Id: 1, _); }", "Node A(Todo t) => <p>{t is (Id: 3, _) ? t.Id : 2}</p>;")]
    [InlineData("record Todo(int Id, string Text) { public static bool Is(object o) => o is Todo(I$$d: 1, _); }", "Node A(Todo t) => <p>{t switch { (Id: 3, Text: \"\") => 1, _ => 2 }}</p>;")]
    [InlineData("record struct Todo(int I$$d, string Text) { public static bool Is(Todo? o) => o is (Id: 1, _); }", "Node A(Todo t) => <p>{t is (Id: 3, _) ? t.Id : 2}</p>;")]
    [InlineData("record Todo<T>(T I$$d, string Text) { static bool Is(Todo<int> t) => t is (Id: 1, _); }", "Node A(Todo<int> t) => <p>{t is (Id: 3, _) ? t.Id : 2}</p>;")]
    public Task Renames_a_property_in_positional_patterns(string code, string csxm) => ExpectRename("Number", "namespace App;\n" + code, csxm,
        "namespace App;\n" + code.Replace("$$", "").Replace("Id", "Number"), csxm.Replace("Id", "Number"));

    [Fact]
    public Task Renames_only_the_parameter_when_the_record_declares_the_property_itself() => ExpectRename("Number",
        "namespace App;\nrecord Todo(int Id, string Text) { public int Id { get; } = Id; static bool Is(Todo t) => t is (I$$d: 1, _); }", "Node A(Todo t) => <p>{t is (Id: 3, _) ? t.Id : 2}</p>;",
        "namespace App;\nrecord Todo(int Number, string Text) { public int Id { get; } = Number; static bool Is(Todo t) => t is (Number: 1, _); }", "Node A(Todo t) => <p>{t is (Number: 3, _) ? t.Id : 2}</p>;");

    [Fact]
    public async Task Positional_patterns_of_other_types_stay()
    {
        var workspace = await CreateAsync("namespace App;\nrecord Todo(int I$$d, string Text);\nrecord Other(int Id, string Text);",
            "Node A(Todo t, Other o, (int Id, int B) p) => <p>{t is ([|Id|]: 3, _)}{o is (Id: 3, _)}{p is (Id: 3, _)}</p>;");
        workspace.ExpectMarked((await workspace.AtCaretAsync((snapshot, path, position, cancel) =>
            CSharpFiles.ReferencesAsync(snapshot, path, position, true, cancel))).Select(d => (d.Path, d.Span)));
    }

    [Fact]
    public async Task Renames_from_a_positional_pattern_in_a_csxm_file_across_projects()
    {
        var workspace = await TestWorkspace.CreateAsync(("Test.csxm", "Node A(Lib.Todo t) => <p>{t is (I$$d: 3, _)}</p>;"), ("Lib/Todo.cs", "namespace Lib;\npublic record Todo(int Id, string Text);"));
        var changed = await workspace.RenameAsync("Number");
        Assert.Equal("Node A(Lib.Todo t) => <p>{t is (Number: 3, _)}</p>;", changed["Test.csxm"]);
        Assert.Equal("namespace Lib;\npublic record Todo(int Number, string Text);", changed["Todo.cs"]);
    }

    [Theory]
    [InlineData("class St$$ore { public Store() { } ~Store() { } }")]
    [InlineData("class Store { public St$$ore() { } ~Store() { } }")]
    [InlineData("class Store { public Store() { } ~Store() { } static object A = new $$Store(); }")]
    [InlineData("class Store { public Store() : this(1) { } public Store(int n) { } static Store$$ A = new(); }")]
    public Task Renames_a_class_with_its_constructors(string code) => ExpectRename("Shop", "namespace App;\n" + code, "Node A(Store s) => <p>{new Store()}</p>;",
        "namespace App;\n" + code.Replace("$$", "").Replace("Store", "Shop"), "Node A(Shop s) => <p>{new Shop()}</p>;");

    [Fact]
    public Task Renames_a_component_and_both_of_its_tags() => ExpectRename("Box", "namespace App;\nclass Page { Node Show() => App.$$Card.Create(\"a\"); }",
        "Node Card(string title, Node? children = null) => <p>{title}{children}</p>;\nNode A() => <Card title=\"a\">b</Card>;",
        "namespace App;\nclass Page { Node Show() => App.Box.Create(\"a\"); }", "Node Box(string title, Node? children = null) => <p>{title}{children}</p>;\nNode A() => <Box title=\"a\">b</Box>;");

    [Fact]
    public Task Renames_what_implements_or_overrides_it() => ExpectRename("Load",
        "namespace App;\ninterface IStore { void Re$$ad(); }\nabstract class Base : IStore { public abstract void Read(); }\nclass Store : Base { public override void Read() { } }",
        "Node A(Store s) => <p onClick={_ => s.Read()}/>;",
        "namespace App;\ninterface IStore { void Load(); }\nabstract class Base : IStore { public abstract void Load(); }\nclass Store : Base { public override void Load() { } }",
        "Node A(Store s) => <p onClick={_ => s.Load()}/>;");

    [Theory]
    [InlineData("class No$$teAttribute : Attribute;\n[Note] class B;", "MarkAttribute")]
    [InlineData("class NoteAttribute : Attribute;\n[No$$te] class B;", "Mark")]
    public Task Renames_an_attribute_where_its_name_is_short(string code, string newName) => ExpectRename(newName, "namespace App;\n" + code, "[Note] Node A() => <p/>;",
        "namespace App;\n" + code.Replace("$$", "").Replace("Note", "Mark"), "[Mark] Node A() => <p/>;");

    [Fact]
    public Task Renames_a_namespace() => ExpectRename("Data", "namespace App.Mod$$els;\npublic record Todo;", "using App.Models;\nNode A(Todo? todo) => <p>{todo}</p>;",
        "namespace App.Data;\npublic record Todo;", "using App.Data;\nNode A(Todo? todo) => <p>{todo}</p>;");

    [Theory]
    [InlineData("namespace App;\nclass B { int A() { var co$$unt = 1; return count; } }", "Node A() => <p/>;")]
    [InlineData("namespace App;\npublic record Todo { static object A() { v$$ar todo = new Todo(); return todo; } }", "Node A(Todo t) => <p/>;")]
    [InlineData("namespace App;\nclass B { str$$ing A = \"\"; }", "Node A(string s) => <p/>;")]
    [InlineData("namespace App;\nclass B { } $$ ", "Node A(string s) => <p/>;")]
    public async Task Leaves_the_rest_to_the_CSharp_support(string code, string csxm)
    {
        var workspace = await CreateAsync(code, csxm);
        Assert.Null(await workspace.AtCaretAsync(CSharpFiles.PrepareRenameAsync));
        Assert.Null(await RenameAsync(workspace, "other"));
    }

    [Theory]
    [InlineData("namespace App;\nclass Store : IDisposable { public void Dis$$pose() { } }", "Node A(Store s) => <p onClick={_ => s.Dispose()}/>;", "Close", "'Dispose' belongs to 'IDisposable', which is declared outside this workspace.")]
    [InlineData("namespace A$$pp;\nclass B;", "Node A() => <p>{typeof(App.B)}</p>;", "Other", "Some .csxm files are in 'App' because of their folder or project.")]
    [InlineData("namespace App;\npublic class Sto$$re;", "Node A(Store s) => <p/>;", "a b", "'a b' isn't a valid name.")]
    public async Task Explains_what_cant_be_renamed(string code, string csxm, string newName, string message) =>
        Assert.Equal(message, (await Assert.ThrowsAsync<ArgumentException>(async () => await RenameAsync(await CreateAsync(code, csxm), newName))).Message);

    [Fact]
    public async Task Renames_the_class_of_a_constant()
    {
        var workspace = await TestWorkspace.CreateAsync(("Card.csxm", Card.Replace("<p>", "<p className={CardStyles.IsOpen}>")), ("Card.module.css", ".is-open {}"),
            ("Code.cs", "namespace App;\nclass B { string A = CardStyles.Is$$Open; }"));
        var changed = await workspace.ApplyAsync((await RenameAsync(workspace, "IsShown"))!);
        Assert.Equal(".is-shown {}", changed["Card.module.css"]);
        Assert.Contains("CardStyles.IsShown", changed["Code.cs"]);
        Assert.Contains("CardStyles.IsShown", changed["Card.csxm"]);
    }

    [Fact]
    public async Task Works_across_projects()
    {
        var workspace = await TestWorkspace.CreateAsync(("Test.csxm", "Node A(Lib.Todo todo) => <p>{todo.Title}</p>;"), ("Lib/Todo.cs", "namespace Lib;\npublic record Todo(string Tit$$le);"));
        var changed = await workspace.ApplyAsync((await RenameAsync(workspace, "Text"))!);
        Assert.Equal("Node A(Lib.Todo todo) => <p>{todo.Text}</p>;", changed["Test.csxm"]);
        Assert.Equal("namespace Lib;\npublic record Todo(string Text);", changed["Todo.cs"]);
    }

    [Fact]
    public async Task A_file_that_isnt_in_a_project_has_no_answers()
    {
        var workspace = await CreateAsync("$$", Card);
        Assert.Empty(await CSharpFiles.ReferencesAsync(workspace.Snapshot, TestWorkspace.FullPath("Other.cs"), new(0, 0), true, default));
        Assert.Null(await CSharpFiles.PrepareRenameAsync(workspace.Snapshot, TestWorkspace.FullPath("Other.cs"), new(0, 0), default));
    }
}
