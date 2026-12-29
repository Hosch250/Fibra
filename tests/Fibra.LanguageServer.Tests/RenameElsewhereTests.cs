using Fibra.LanguageServer.Features;
using Fibra.LanguageServer.Protocol;
using Fibra.LanguageServer.Workspaces;

namespace Fibra.LanguageServer.Tests;

/// <summary>Renames that Visual Studio does in the .cs files, and the server in the others.</summary>
public class RenameElsewhereTests
{
    private const string Note = "namespace App;\npublic record Note(string Text)\n{\n    public const int Max = 4;\n    public static int Read(int a) => a;\n    public static int Read(string[] a) => 1;\n}\n";
    private const string Page = "Node A(Note note) => <p>{note.Text}{Note.Max}{Note.Read(1)}</p>;";
    private const string InNote = "Agg(NsName(App),AggName(Note,TypeVarCnt(0)))";
    private const string Int = "Param(AggType(Agg(NsName(System),AggName(Int32,TypeVarCnt(0))),TypeParams()))";
    private const string Strings = "Param(Array(1,AggType(Agg(NsName(System),AggName(String,TypeVarCnt(0))),TypeParams())))";

    private static readonly string Project = TestWorkspace.FullPath("App.csproj");

    private static async Task<TestWorkspace> CreateAsync()
    {
        var workspace = await TestWorkspace.CreateAsync(("Page.csxm", Page), ("Note.cs", Note));
        workspace.SetProjectPath("App", Project);
        return workspace;
    }

    [Theory]
    [InlineData($"Membvar({InNote},MembvarName(Max))", "Most", "Node A(Note note) => <p>{note.Text}{Note.Most}{Note.Read(1)}</p>;")]
    [InlineData($"Prop({InNote},PropName(Text),TypeVarCnt(0),Params())", "Body", "Node A(Note note) => <p>{note.Body}{Note.Max}{Note.Read(1)}</p>;")]
    [InlineData($"Meth({InNote},MethName(Read),TypeVarCnt(0),Params({Int}))", "Load", "Node A(Note note) => <p>{note.Text}{Note.Max}{Note.Load(1)}</p>;")]
    [InlineData(InNote, "Memo", "Node A(Memo note) => <p>{note.Text}{Memo.Max}{Memo.Read(1)}</p>;")]
    public async Task Changes_the_other_files_by_the_name_that_Visual_Studio_gives(string rqName, string newName, string after)
    {
        var workspace = await CreateAsync();
        var (others, done) = await (await RenameElsewhere.FindAsync(workspace.Snapshot, rqName, Project, default))!.GetEditsAsync(newName, default);
        Assert.Equal(after, Assert.Single(await workspace.ApplyAsync(others)).Value);
        Assert.Equal("Note.cs", Assert.Single(await workspace.ApplyAsync(done)).Key);
    }

    [Theory]
    // The other overload, and a type and a namespace that aren't there.
    [InlineData($"Meth({InNote},MethName(Read),TypeVarCnt(0),Params({Strings}))")]
    [InlineData("Agg(NsName(App),AggName(Other,TypeVarCnt(0)))")]
    [InlineData("Ns(NsName(Other))")]
    public async Task Nothing_to_do_for_names_that_no_other_file_has(string rqName) =>
        Assert.Null(await RenameElsewhere.FindAsync((await CreateAsync()).Snapshot, rqName, Project, default));

    [Theory]
    [InlineData("Te|xt", "note.Body")]
    // There, Visual Studio tells which symbol it is.
    [InlineData("M|ax", null)]
    // No other file has it.
    [InlineData("int |a", null)]
    public async Task Parameters_are_found_by_their_position_in_the_unsaved_text(string marked, string? after)
    {
        var workspace = await CreateAsync();
        var text = "// new\n" + Note;
        var before = text[..(text.IndexOf(marked.Replace("|", "")) + marked.IndexOf('|'))].Split('\n');
        var found = await RenameElsewhere.FindAsync(workspace.Snapshot, TestWorkspace.FullPath("Note.cs"), text, new(before.Length - 1, before[^1].Length), default);
        Assert.Equal(after is null, found is null);
        if (after is not null) Assert.Contains(after, (await workspace.ApplyAsync((await found!.GetEditsAsync("Body", default)).Others))["Page.csxm"]);
    }

    [Fact]
    public async Task The_server_knows_the_new_name_before_the_files_are_saved()
    {
        var snapshot = (await CreateAsync()).Snapshot;
        var workspace = new FibraWorkspace(_ => Task.FromResult(snapshot.Solution));
        var before = await workspace.GetSnapshotAsync(default);
        var (_, done) = await (await RenameElsewhere.FindAsync(before, InNote, Project, default))!.GetEditsAsync("Memo", default);
        await workspace.ApplyAsync(before, done, default);
        await workspace.GetSnapshotAsync(default);
        // The second time, the file already has it.
        await workspace.ApplyAsync(before, done, default);
        Assert.Equal(Note.Replace("Note", "Memo"), (await (await workspace.GetSnapshotAsync(default)).DocumentAt(TestWorkspace.FullPath("Note.cs"))!.GetTextAsync()).ToString());
    }

    [Fact]
    public async Task Works_when_the_file_of_the_class_is_renamed_too()
    {
        // A name that no other test uses, because this deletes the file.
        var workspace = await TestWorkspace.CreateAsync(("Page.csxm", "Node A(Moved note) => <p/>;"), ("Moved.cs", "namespace App;\npublic class Moved;\n"));
        workspace.SetProjectPath("App", Project);
        var loading = new TaskCompletionSource<Microsoft.CodeAnalysis.Solution>();
        var loads = 0;
        var server = new FibraWorkspace(_ => loads++ == 0 ? Task.FromResult(workspace.Snapshot.Solution) : loading.Task);
        var before = await server.GetSnapshotAsync(default);
        var renaming = (await RenameElsewhere.FindAsync(before, "Agg(NsName(App),AggName(Moved,TypeVarCnt(0)))", Project, default))!;
        await renaming.GetEditsAsync("Renamed", default);

        File.Delete(TestWorkspace.FullPath("Moved.cs"));
        server.Reload();
        var loaded = server.GetSnapshotAsync(default);
        var (others, done) = await renaming.GetEditsAsync("Renamed", default);
        Assert.Equal("Node A(Renamed note) => <p/>;", (await workspace.ApplyAsync(others))["Page.csxm"]);
        // Doesn't wait for the projects, which takes many seconds.
        await server.ApplyAsync(before, done, default);
        Assert.False(loaded.IsCompleted);
        loading.SetResult(workspace.Snapshot.Solution);
        await loaded;
    }

    [Fact]
    public async Task Knows_which_files_the_projects_have()
    {
        var snapshot = (await CreateAsync()).Snapshot;
        var workspace = new FibraWorkspace(_ => Task.FromResult(snapshot.Solution));
        await workspace.GetSnapshotAsync(default);
        Assert.True(workspace.HasFile(TestWorkspace.FullPath("Note.cs")));
        Assert.True(workspace.HasFile(TestWorkspace.FullPath("Page.csxm")));
        Assert.False(workspace.HasFile(TestWorkspace.FullPath("New.cs")));
    }
}
