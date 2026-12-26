using Fibra.Compiler.Css;

namespace Fibra.Compiler;

/// <summary>
/// Names the C# files that are generated. Two files of a project must never get the same name, because the generator
/// then fails for all of them. So the folders stay in the name.
/// </summary>
internal static class HintNames
{
    public static string Of(string directory, string path)
    {
        var (from, to) = (CssFiles.Parts(directory), CssFiles.Parts(path));
        var shared = 0;
        while (shared < from.Count && shared < to.Count && string.Equals(from[shared], to[shared], StringComparison.OrdinalIgnoreCase)) shared++;
        // Roslyn accepts no "..", which leads to files from outside the project.
        var parts = Enumerable.Repeat("__", from.Count - shared).Concat(to.Skip(shared).Select(Escape));
        return string.Join("/", parts) + ".g.cs";
    }

    /// <summary>Roslyn throws for the other characters that a file name can have, such as "&amp;".</summary>
    private static string Escape(string name) =>
        string.Concat(name.Select(c => char.IsLetterOrDigit(c) || ".,-+_ ()[]{}".Contains(c) ? c.ToString() : $"_{(int)c:x}"));
}
