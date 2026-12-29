using System.Text.RegularExpressions;
using Fibra.Compiler.Css;
using Fibra.LanguageServer.Protocol;
using Fibra.LanguageServer.Workspaces;

namespace Fibra.LanguageServer.Features;

/// <summary>Renames a class in its .module.css file, together with its constant in C#. It can start in either.</summary>
internal static partial class StylesRename
{
    /// <summary>From the CSS file, where the new name is a class name. VS Code offers it with the dot. Null for anything else than a class.</summary>
    /// <exception cref="ArgumentException">The new name can't be used. The message is for the user.</exception>
    public static async Task<WorkspaceEdit?> FromCssAsync(Snapshot snapshot, StylesFile file, int position, string newName, CancellationToken cancel) =>
        file.ClassAt(position) is { } use ? await GetEditAsync(snapshot, file, use.Name, newName.TrimStart('.'), cancel) : null;

    /// <summary>From C#, where the new name is that of the constant. A class name such as "is-open" works too.</summary>
    /// <exception cref="ArgumentException">The new name can't be used. The message is for the user.</exception>
    public static async Task<WorkspaceEdit?> FromConstantAsync(Snapshot snapshot, StylesFile file, string constant, string newName, CancellationToken cancel) =>
        file.OwnerOf(constant) is { } owner ? await GetEditAsync(snapshot, file, owner.Name, ClassNameFor(newName, owner.Name), cancel) : null;

    private static async Task<WorkspaceEdit> GetEditAsync(Snapshot snapshot, StylesFile file, string oldName, string newName, CancellationToken cancel)
    {
        var constant = StylesWriter.ConstantName(newName);
        Check(file, oldName, newName, constant);
        var inCss = file.Classes.Where(use => use.Name == oldName).Select(use => new SourceSpan(file.Path, file.Text, new(use.Start, use.Length)));
        var edits = inCss.Select(span => (span, newName)).ToList();
        if (StylesWriter.ConstantName(oldName) != constant)
            edits.AddRange((await SymbolFinding.ReferencesAsync(snapshot, await file.ConstantsOfAsync(snapshot, oldName, cancel), cancel)).Select(span => (span, constant)));
        return Rename.ToEdit(edits);
    }

    private static void Check(StylesFile file, string oldName, string newName, string constant)
    {
        if (!ClassName().IsMatch(newName)) throw new ArgumentException($"'{newName}' isn't a valid class name.");
        if (constant == StylesWriter.ClassName(file.Path)) throw new ArgumentException($"The constant of '.{newName}' would have the name of its class, '{constant}'.");
        if (file.Classes.FirstOrDefault(use => use.Name != oldName && StylesWriter.ConstantName(use.Name) == constant) is { } other)
            throw new ArgumentException($"'.{other.Name}' already has the constant '{constant}'.");
    }

    /// <summary>The class name for a constant, written like the old one: "IsShown" is "is-shown" if that was "is-open".</summary>
    private static string ClassNameFor(string constant, string oldName)
    {
        if (StylesWriter.ConstantName(constant) != constant || StylesWriter.ConstantName(oldName) == oldName) return constant;
        var isCamelCase = !oldName.Contains('-') && !oldName.Contains('_') && oldName.Any(char.IsUpper);
        var name = isCamelCase ? char.ToLowerInvariant(constant[0]) + constant[1..]
            : NextWord().Replace(constant, oldName.Contains('_') && !oldName.Contains('-') ? "_" : "-").ToLowerInvariant();
        // Not every constant has such a name, for example "IsHTML".
        return StylesWriter.ConstantName(name) == constant ? name : constant;
    }

    /// <summary>Without what would need an escape.</summary>
    [GeneratedRegex(@"^(--|-?[\p{L}_])[\p{L}\p{Nd}_-]*$")]
    private static partial Regex ClassName();

    [GeneratedRegex(@"(?<=[\p{Ll}\p{Nd}])(?=\p{Lu})")]
    private static partial Regex NextWord();
}
