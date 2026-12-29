using System.Diagnostics;
using Fibra.LanguageServer.Workspaces;
using Microsoft.CodeAnalysis;

namespace Fibra.LanguageServer.Tests;

/// <summary>The server has to go on when it can't read everything.</summary>
public sealed class ProjectLoaderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("fibra-loader-").FullName;

    [Fact]
    public void Links_to_a_folder_around_them_are_not_followed()
    {
        var file = Path.Combine(_root, "App", "A.csxm");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "");
        Link(Path.Combine(_root, "App", "loop"), _root);
        Assert.Equal([file], ProjectLoader.Files(_root));
    }

    [Fact]
    public void Links_to_other_folders_are_followed()
    {
        Directory.CreateDirectory(Path.Combine(_root, "Shared"));
        Directory.CreateDirectory(Path.Combine(_root, "App"));
        File.WriteAllText(Path.Combine(_root, "Shared", "A.csxm"), "");
        Link(Path.Combine(_root, "App", "Shared"), Path.Combine(_root, "Shared"));
        Assert.Equal([Path.Combine(_root, "App", "Shared", "A.csxm")], ProjectLoader.Files(Path.Combine(_root, "App")));
    }

    [Fact]
    public async Task A_folder_that_is_gone_has_no_projects()
    {
        var solution = await new ProjectLoader(_ => { }).LoadAsync([Path.Combine(_root, "gone")], default);
        Assert.Empty(solution.Projects);
    }

    [Theory]
    [InlineData("<ProjectReference Include=\"..\\Shared\\Shared.csproj\"/>", true)]
    [InlineData("<ProjectReference Include=\"../shared/shared.csproj\"/>", true)]
    [InlineData("<ProjectReference Include=\"Shared.csproj\"/>", true)]
    [InlineData("<ProjectReference Include=\"../Shared/Not.Shared.csproj\"/>", false)]
    [InlineData("<PackageReference Include=\"Shared\"/>", false)]
    public void Finds_projects_that_refer_to_another(string text, bool expected) =>
        Assert.Equal(expected, ProjectLoader.RefersToAny(text, [Path.Combine(_root, "Other.csproj"), Path.Combine(_root, "Shared.csproj")]));

    [Fact]
    public async Task Loading_that_failed_is_tried_again()
    {
        var loads = 0;
        var workspace = new FibraWorkspace(_ => ++loads == 2 ? throw new IOException("busy") : Task.FromResult(new AdhocWorkspace().CurrentSolution));
        await workspace.GetSnapshotAsync(default);
        workspace.Reload();
        await Assert.ThrowsAsync<IOException>(() => workspace.GetSnapshotAsync(default));
        await workspace.GetSnapshotAsync(default);
        Assert.Equal(3, loads);
    }

    /// <summary>On Windows a junction, because a symbolic link needs special rights there.</summary>
    private static void Link(string link, string target)
    {
        if (!OperatingSystem.IsWindows()) Directory.CreateSymbolicLink(link, target);
        else Process.Start(new ProcessStartInfo("cmd", ["/c", "mklink", "/J", link, target]) { RedirectStandardOutput = true })!.WaitForExit();
    }

    public void Dispose()
    {
        // The links first, or what they lead to is deleted through them.
        foreach (var link in Directory.GetDirectories(_root).SelectMany(Directory.GetDirectories).Where(d => new DirectoryInfo(d).LinkTarget is not null)) Directory.Delete(link);
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Folders_on_another_drive_or_with_two_dots_in_the_name()
    {
        Assert.True(ProjectLoader.IsBelow(Path.GetFullPath("/a/..b"), Path.GetFullPath("/a")));
        Assert.False(ProjectLoader.IsBelow(Path.GetFullPath("/ab"), Path.GetFullPath("/a")));
        if (OperatingSystem.IsWindows()) Assert.False(ProjectLoader.IsBelow(@"D:\b", @"C:\a"));
    }
}
