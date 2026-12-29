namespace Fibra.Compiler.Css;

/// <summary>What the generator and the build task must agree on about a CSS file. Fibra.Build compiles this file too.</summary>
public static class CssFiles
{
    public const string ModuleExtension = ".module.css";

    public static bool IsCss(string path) => path.EndsWith(".css", StringComparison.OrdinalIgnoreCase);
    public static bool IsModule(string path) => path.EndsWith(ModuleExtension, StringComparison.OrdinalIgnoreCase);

    /// <summary>With forward slashes. A file from outside the project, such as a linked one, counts as at its root.</summary>
    public static string RelativePath(string projectDirectory, string path)
    {
        var (project, file) = (Parts(projectDirectory), Parts(path));
        var isInside = project.Count > 0 && file.Count > project.Count && project.SequenceEqual(file.Take(project.Count), StringComparer.OrdinalIgnoreCase);
        return isInside ? string.Join("/", file.Skip(project.Count)) : file[^1];
    }

    /// <summary>The folders and the file in a path. MSBuild leaves ".." in the paths of linked files, so it's resolved here.</summary>
    public static List<string> Parts(string path)
    {
        var parts = new List<string>();
        foreach (var part in path.Split('/', '\\'))
        {
            if (part == ".." && parts.Count > 0) parts.RemoveAt(parts.Count - 1);
            else if (part is not ("" or "." or "..")) parts.Add(part);
        }
        return parts;
    }

    /// <summary>What makes a file's class names unique. The same on every machine, so that builds are reproducible.</summary>
    public static string Suffix(string assemblyName, string relativePath)
    {
        const string digits = "0123456789abcdefghijklmnopqrstuvwxyz";
        var hash = 2166136261u; // FNV-1a
        foreach (var c in assemblyName + "/" + relativePath) hash = unchecked((hash ^ c) * 16777619u);
        var suffix = new char[7];
        suffix[0] = '_';
        for (var i = 1; i < suffix.Length; i++, hash /= 36) suffix[i] = digits[(int)(hash % 36)];
        return new(suffix);
    }
}
