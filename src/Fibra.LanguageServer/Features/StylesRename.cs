using System.Text.RegularExpressions;
using Fibra.Compiler.Css;
using Fibra.LanguageServer.Protocol;
using Fibra.LanguageServer.Workspaces;
using Microsoft.CodeAnalysis;

namespace Fibra.LanguageServer.Features;

/// <summary>Renames a class or an animation in its .module.css file, together with its constant in C#. It can start in either.</summary>
internal static partial class StylesRename
{
    /// <summary>The class or animation at a position in the CSS file.</summary>
    public static async Task<PrepareRename?> PrepareAsync(Snapshot snapshot, StylesFile file, int position, CancellationToken cancel) =>
        await file.NameAtAsync(snapshot, position, cancel) is { At: var use } ? new(file.Text.ToRange(new(use.Start, use.Length)), use.Name) : null;

    /// <summary>From the CSS file, where the new name is one of CSS. VS Code offers a class with the dot. Null for anything else.</summary>
    /// <exception cref="ArgumentException">The new name can't be used. The message is for the user.</exception>
    public static async Task<WorkspaceEdit?> FromCssAsync(Snapshot snapshot, StylesFile file, int position, string newName, CancellationToken cancel) =>
        await file.NameAtAsync(snapshot, position, cancel) is { } use ? await GetEditAsync(snapshot, use.File, use.Name, newName.TrimStart('.'), cancel) : null;

    /// <summary>From C#, where the new name is that of the constant. A name as in CSS, such as "is-open", works too.</summary>
    /// <exception cref="ArgumentException">The new name can't be used. The message is for the user.</exception>
    public static async Task<WorkspaceEdit?> FromConstantAsync(Snapshot snapshot, StylesFile file, ISymbol constant, string newName, CancellationToken cancel) =>
        file.OwnerOf(constant) is { } owner ? await GetEditAsync(snapshot, file, owner, CssNameFor(newName, owner.Name), cancel) : null;

    private static async Task<WorkspaceEdit> GetEditAsync(Snapshot snapshot, StylesFile file, CssName old, string newName, CancellationToken cancel)
    {
        var constant = StylesWriter.ConstantName(newName);
        Check(file, old, newName, constant);
        var edits = file.UsesOf(old).Concat(await file.CompositionsOfAsync(snapshot, old, cancel)).Select(span => (span, newName)).ToList();
        if (StylesWriter.ConstantName(old.Name) != constant)
            edits.AddRange((await SymbolFinding.ReferencesAsync(snapshot, await file.ConstantsOfAsync(snapshot, old, cancel), cancel)).Select(span => (span, constant)));
        return Rename.ToEdit(edits);
    }

    private static void Check(StylesFile file, CssName old, string newName, string constant)
    {
        if (!ValidName().IsMatch(newName)) throw new ArgumentException($"'{newName}' isn't a valid {(old.Kind == CssNameKind.Class ? "class name" : "name for @keyframes")}.");
        if (old.Kind == CssNameKind.Keyframes) CheckAnimation(file, old, newName);
        if (StylesWriter.ReservedName(file.Css, StylesWriter.ClassName(file.Path), old.Kind, constant) is { } reserved)
            throw new ArgumentException($"The constant of '{StylesWriter.Written(old.Kind, newName)}' would have the name of {reserved}.");
        if (file.Css.Names.FirstOrDefault(use => use.Kind == old.Kind && use.Name != old.Name && StylesWriter.ConstantName(use.Name) == constant) is { } other)
            throw new ArgumentException($"'{StylesWriter.Written(other.Kind, other.Name)}' already has the constant '{constant}'.");
    }

    /// <summary>With these names, the CSS would mean something else.</summary>
    private static void CheckAnimation(StylesFile file, CssName old, string newName)
    {
        if (newName == old.Name) return;
        if (CssModule.IsKeyword(newName)) throw new ArgumentException($"'{newName}' has another meaning in 'animation'.");
        if (file.Css.UsesOtherAnimation(newName)) throw new ArgumentException($"The file already uses an animation '{newName}' from elsewhere.");
    }

    /// <summary>The name in CSS for a constant, written like the old one: "IsShown" is "is-shown" if that was "is-open".</summary>
    private static string CssNameFor(string constant, string oldName)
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
    private static partial Regex ValidName();

    [GeneratedRegex(@"(?<=[\p{Ll}\p{Nd}])(?=\p{Lu})")]
    private static partial Regex NextWord();
}
