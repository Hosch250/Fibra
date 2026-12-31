using Fibra.Compiler.Css;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Fibra.Compiler;

/// <summary>The MSBuild properties that the lowering depends on. Fibra.Sdk.targets makes them visible to the compiler.</summary>
/// <param name="HasSignaturesOnly">True for the builds that editors run in the background (spec 9.3).</param>
/// <param name="SplitsLazy">Whether publishing splits [Lazy] components off this project (spec 5.11).</param>
/// <param name="HasDevTools">Whether DevTools can open the files of components (spec 7.1).</param>
public sealed record ProjectSettings(string RootNamespace, string AssemblyName, string Directory, bool HasSignaturesOnly, bool SplitsLazy, bool HasDevTools)
{
    public static ProjectSettings Read(AnalyzerConfigOptions options) => new(
        Read(options, "RootNamespace"), Read(options, "AssemblyName"), Read(options, "ProjectDir"),
        IsTrue(options, "FibraSignaturesOnly"), IsTrue(options, "FibraSplitsLazyCode"), IsTrue(options, "FibraDevTools"));

    private static bool IsTrue(AnalyzerConfigOptions options, string property) =>
        string.Equals(Read(options, property), "true", StringComparison.OrdinalIgnoreCase);

    private static string Read(AnalyzerConfigOptions options, string property) =>
        options.TryGetValue("build_property." + property, out var value) ? value : "";

    /// <summary>With forward slashes. A file from outside the project, such as a linked one, counts as at its root.</summary>
    public string RelativePath(string path) => CssFiles.RelativePath(Directory, path);

    /// <summary>The name of the C# file that is generated for a file.</summary>
    public string HintName(string path) => HintNames.Of(Directory, path);

    /// <summary>RootNamespace plus the folder path, as Razor does it.</summary>
    public string DefaultNamespace(string path)
    {
        var parts = RelativePath(path).Split('/');
        var folders = parts.Take(parts.Length - 1).Select(ToIdentifier);
        return string.Join(".", new[] { RootNamespace }.Concat(folders).Where(part => part != ""));
    }

    private static string ToIdentifier(string folder)
    {
        var name = new string([.. folder.Select(c => SyntaxFacts.IsIdentifierPartCharacter(c) ? c : '_')]);
        return SyntaxFacts.IsIdentifierStartCharacter(name[0]) ? name : "_" + name;
    }
}
