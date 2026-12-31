using Fibra.Compiler.Css;
using Microsoft.Build.Framework;

namespace Fibra.Build;

/// <summary>Warns about files that a "url(…)" names and that aren't in wwwroot (spec 5.12). The browser would only log a 404.</summary>
public sealed class CheckCssUrls : Microsoft.Build.Utilities.Task
{
    [Required] public ITaskItem[] Files { get; set; } = [];
    [Required] public string ProjectDirectory { get; set; } = "";

    public override bool Execute()
    {
        foreach (var path in Files.Select(file => file.GetMetadata("FullPath")).Where(path => !IsBlazors(path))) Check(path);
        return !Log.HasLoggedErrors;
    }

    /// <summary>Not an Exclude in the target: for a pattern there, MSBuild goes through all folders of the project.</summary>
    private static bool IsBlazors(string path) =>
        path.EndsWith(".razor.css", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".cshtml.css", StringComparison.OrdinalIgnoreCase);

    private void Check(string path)
    {
        var css = File.ReadAllText(path);
        foreach (var url in CssUrl.In(css))
        {
            if (url.FindError(ProjectDirectory, Path.GetDirectoryName(path)!, File.Exists) is not { } error) continue;
            var (line, column) = Position(css, url.Start);
            var (endLine, endColumn) = Position(css, url.Start + url.Length);
            Log.LogWarning(null, CssUrl.MissingFile, null, path, line, column, endLine, endColumn, "{0}", error);
        }
    }

    /// <summary>Both count from 1.</summary>
    private static (int Line, int Column) Position(string text, int offset)
    {
        var before = text[..offset];
        return (before.Count(c => c == '\n') + 1, offset - before.LastIndexOf('\n'));
    }
}
