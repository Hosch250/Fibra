using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;

namespace Fibra.LanguageServer.Workspaces;

/// <summary>
/// Opens the Fibra projects below the editor's folders, along with the projects they refer to. And those that refer to any of
/// these, such as a server that shares types with the app: a rename has to reach them.
/// </summary>
internal sealed class ProjectLoader(Action<string> log)
{
    // Fibra.Sdk.targets then keeps what this writes apart from what the editor's own build writes.
    private static readonly Dictionary<string, string> Properties = new() { ["FibraLanguageServer"] = "true" };

    private static readonly string[] SkippedFolders = ["bin", "obj", "node_modules"];

    public async Task<Solution> LoadAsync(IEnumerable<string> folders, CancellationToken cancel)
    {
        var workspace = MSBuildWorkspace.Create(Properties);
        using var _ = workspace.RegisterWorkspaceFailedHandler(failure => log($"{failure.Diagnostic.Kind}: {failure.Diagnostic.Message}"));
        var files = folders.Select(Path.GetFullPath).SelectMany(Files).Distinct(Snapshot.PathComparer).ToList();
        foreach (var path in ProjectsWithCsxm(files)) await OpenAsync(path);

        var others = files.Where(IsProject).Except(Opened(), Snapshot.PathComparer).Select(path => (path, text: TextOf(path))).ToList();
        while (others.FirstOrDefault(other => RefersToAny(other.text, Opened())) is { path: not null } next)
        {
            others.Remove(next);
            await OpenAsync(next.path);
        }
        return workspace.CurrentSolution;

        IEnumerable<string> Opened() => workspace.CurrentSolution.Projects.Select(project => project.FilePath).OfType<string>();

        async Task OpenAsync(string path)
        {
            if (Opened().Contains(path, Snapshot.PathComparer)) return;
            try { await workspace.OpenProjectAsync(path, cancellationToken: cancel); }
            catch (Exception error) when (error is not OperationCanceledException) { log($"Can't open {path}. {error}"); }
        }
    }

    private static bool IsProject(string file) => file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> ProjectsWithCsxm(List<string> files)
    {
        var csxFolders = files.Where(Snapshot.IsCsxm).Select(Path.GetDirectoryName).ToHashSet(Snapshot.PathComparer);
        return files.Where(IsProject).Where(project => csxFolders.Any(csx => IsBelow(csx!, Path.GetDirectoryName(project)!)));
    }

    /// <summary>Only looks for the names in the text, because evaluating every project of a large folder would take too long.</summary>
    public static bool RefersToAny(string projectText, IEnumerable<string> projects) =>
        projects.Any(project => Regex.IsMatch(projectText, $@"[\\/""]{Regex.Escape(Path.GetFileName(project))}""", RegexOptions.IgnoreCase));

    private static string TextOf(string path)
    {
        try { return File.ReadAllText(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return ""; }
    }

    public static IEnumerable<string> Files(string folder) => ReadOrNone(() => Directory.GetFiles(folder)).Concat(
        ReadOrNone(() => Directory.GetDirectories(folder)).Where(sub => IsSearched(sub) && !IsLoop(sub)).SelectMany(Files));

    /// <summary>Without permission, or when the folder was just deleted, the others still count.</summary>
    private static string[] ReadOrNone(Func<string[]> read)
    {
        try { return read(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return []; }
    }

    /// <summary>Whether it's a link to a folder that it's in.</summary>
    private static bool IsLoop(string folder)
    {
        try { return Directory.ResolveLinkTarget(folder, returnFinalTarget: true) is { } target && IsBelow(folder, target.FullName); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return true; }
    }

    /// <summary>Not hidden folders, or what a build writes.</summary>
    public static bool IsSearched(string folder) =>
        Path.GetFileName(folder) is var name && !name.StartsWith('.') && !SkippedFolders.Contains(name, Snapshot.PathComparer);

    /// <summary>Also true for the parent itself.</summary>
    public static bool IsBelow(string folder, string parent)
    {
        var path = Path.GetRelativePath(parent, folder);
        // It stays a complete path when the other one is on another drive.
        return !Path.IsPathRooted(path) && path.Split('/', '\\')[0] != "..";
    }
}
