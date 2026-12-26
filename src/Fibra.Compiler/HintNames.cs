namespace Fibra.Compiler;

/// <summary>
/// Names the C# files that are generated. Two files of a project must never get the same name, because the generator
/// then fails for all of them. So the folders stay in the name.
/// </summary>
internal static class HintNames
{
    public static string Of(string directory, string path)
    {
        var (from, to) = (Folders(directory), Folders(path));
        var shared = 0;
        while (shared < from.Count && shared < to.Count && string.Equals(from[shared], to[shared], StringComparison.OrdinalIgnoreCase)) shared++;
        // Roslyn accepts no "..", which leads to files from outside the project.
        var parts = Enumerable.Repeat("__", from.Count - shared).Concat(to.Skip(shared).Select(Escape));
        return string.Join("/", parts) + ".g.cs";
    }

    private static List<string> Folders(string path)
    {
        var folders = new List<string>();
        foreach (var part in path.Split('/', '\\'))
        {
            if (part == ".." && folders.Count > 0) folders.RemoveAt(folders.Count - 1);
            else if (part is not ("" or "." or "..")) folders.Add(part);
        }
        return folders;
    }

    /// <summary>Roslyn throws for the other characters that a file name can have, such as "&amp;".</summary>
    private static string Escape(string name) =>
        string.Concat(name.Select(c => char.IsLetterOrDigit(c) || ".,-+_ ()[]{}".Contains(c) ? c.ToString() : $"_{(int)c:x}"));
}
