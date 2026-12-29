using Fibra.Compiler;
using Fibra.LanguageServer.Protocol;
using Fibra.LanguageServer.Workspaces;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Text;

namespace Fibra.LanguageServer.Features;

/// <summary>Renames in every file. Both tags of an element change together.</summary>
internal static class Rename
{
    /// <summary>What the editor shows to be renamed, or null when that isn't possible here.</summary>
    public static async Task<PrepareRename?> PrepareAsync(Snapshot snapshot, CsxFile file, int position, CancellationToken cancel)
    {
        var name = NameAt(file.Text, position);
        if (name.IsEmpty) return null;
        if (IntrinsicAt(file, position) is null)
        {
            var symbol = await SymbolFinding.FindAsync(snapshot, file, position, cancel);
            if (symbol is null || Target(symbol, file.Text.ToString(name)) is null) return null;
            var declarations = await SymbolFinding.DeclarationsAsync(snapshot, symbol, cancel);
            if (declarations.Count == 0 && (await StylesFeatures.UsesInCssAsync(snapshot, symbol, cancel)).Count == 0) return null;
        }
        return new(file.Text.ToRange(name), file.Text.ToString(name));
    }

    /// <exception cref="ArgumentException">The new name can't be used. The message is for the user.</exception>
    public static async Task<WorkspaceEdit?> GetEditAsync(Snapshot snapshot, CsxFile file, int position, string newName, CancellationToken cancel)
    {
        if (IntrinsicAt(file, position) is { } element) return ToEdit(TagNames(element).Select(span => (new SourceSpan(file.Path, file.Text, span), newName)));

        return await SymbolFinding.FindAsync(snapshot, file, position, cancel) is { } symbol
            ? await GetEditAsync(snapshot, symbol, file.Text.ToString(NameAt(file.Text, position)), newName, cancel) : null;
    }

    /// <summary>What a rename changes, or null for a word such as "var", which stands for a type but isn't its name.</summary>
    public static ISymbol? Target(ISymbol symbol, string written)
    {
        if (symbol is IMethodSymbol { MethodKind: MethodKind.Constructor }) symbol = symbol.ContainingType;
        return written == symbol.Name || IsShortFor(symbol, written) ? symbol : null;
    }

    /// <summary>"Memo" for "MemoAttribute".</summary>
    private static bool IsShortFor(ISymbol symbol, string written) => written + AttributeEnding == symbol.Name;
    private const string AttributeEnding = "Attribute";

    /// <param name="written">The name as it's written where the rename starts.</param>
    /// <exception cref="ArgumentException">The new name can't be used. The message is for the user.</exception>
    public static async Task<WorkspaceEdit?> GetEditAsync(Snapshot snapshot, ISymbol found, string written, string newName, CancellationToken cancel)
    {
        if (Target(found, written) is not { } symbol) return null;
        if (IsShortFor(symbol, written)) newName += AttributeEnding;
        if (symbol is IFieldSymbol && await StylesFile.OfAsync(snapshot, symbol, cancel) is { } styles)
            return await StylesRename.FromConstantAsync(snapshot, styles, symbol.Name, newName, cancel);
        if (!SyntaxFacts.IsValidIdentifier(newName)) throw new ArgumentException($"'{newName}' isn't a valid name.");
        var isComponent = symbol is INamedTypeSymbol type && RelatedSymbols.IsComponent(type);
        if (isComponent && char.IsLower(newName[0])) throw new ArgumentException("The name of a component must start with an uppercase letter.");

        var declarations = await SymbolFinding.DeclarationsAsync(snapshot, symbol, cancel);
        if (declarations.Count == 0) throw new ArgumentException($"'{symbol.Name}' is declared outside this workspace.");
        var referenced = await SymbolFinding.ReferencedAsync(snapshot, symbol, cancel);
        Check(snapshot, symbol, referenced);
        var definitions = referenced.SelectMany(r => r.Definition.Locations).Select(l => SymbolFinding.ToSource(snapshot, l)).OfType<SourceSpan>();
        var uses = referenced.SelectMany(r => SymbolFinding.UsesOf(snapshot, r));
        List<SourceSpan> spans = [.. declarations, .. definitions, .. uses, .. await PositionalPatterns.UsesAsync(snapshot, symbol, cancel)];
        spans.AddRange([.. spans.SelectMany(span => CloseTagOf(snapshot, span))]);
        var shortName = newName.EndsWith(AttributeEnding, StringComparison.Ordinal) ? newName[..^AttributeEnding.Length] : newName;
        // Names that are written in another way, such as "this" for a constructor, stay.
        return ToEdit(spans.Distinct().Where(span => span.Name == symbol.Name || IsShortFor(symbol, span.Name))
            .Select(span => (span, IsAttributeName(snapshot, span) ? newName : Escape(span.Name == symbol.Name ? newName : shortName))));
    }

    /// <summary>Whether everything that has the name can change.</summary>
    private static void Check(Snapshot snapshot, ISymbol symbol, IEnumerable<ReferencedSymbol> referenced)
    {
        if (referenced.FirstOrDefault(r => r.Definition.Name == symbol.Name && r.Definition.Locations.All(l => l.IsInMetadata)) is { } outside)
            throw new ArgumentException($"'{symbol.Name}' belongs to '{outside.Definition.ContainingSymbol.Name}', which is declared outside this workspace.");
        if (symbol is INamespaceSymbol && symbol.Locations.Any(l => l.SourceTree is { } tree
            && snapshot.Solution.GetDocument(tree) is { } document && snapshot.FileOf(document.Id) is not null && SymbolFinding.ToSource(snapshot, l) is null))
            throw new ArgumentException($"Some .csxm files are in '{symbol.ToDisplayString()}' because of their folder or project.");
    }

    /// <summary>The spans of an element's name in its tags.</summary>
    public static IEnumerable<TextSpan> TagNames(MarkupElement element) =>
        element.CloseNameSpan is { } close ? [element.NameSpan, close] : [element.NameSpan];

    /// <summary>The same part of the name in the close tag, if the span is in an open tag's.</summary>
    public static IEnumerable<SourceSpan> CloseTagOf(Snapshot snapshot, SourceSpan name)
    {
        if (!snapshot.Files.TryGetValue(name.Path, out var file)) yield break;
        foreach (var element in file.Elements)
            if (element.NameSpan.Contains(name.Span) && element.CloseNameSpan is { } close && close.Length == element.NameSpan.Length)
                yield return name with { Span = new(close.Start + name.Span.Start - element.NameSpan.Start, name.Span.Length) };
    }

    private static MarkupElement? IntrinsicAt(CsxFile file, int position) =>
        file.ElementNamedAt(position) is { IsIntrinsic: true } element ? element : null;

    /// <summary>In markup, a keyword is written without "@" (spec 3.3).</summary>
    private static bool IsAttributeName(Snapshot snapshot, SourceSpan span) =>
        snapshot.Files.TryGetValue(span.Path, out var file) && file.AttributeNamedAt(span.Span.Start)?.Attribute.NameSpan == span.Span;

    private static string Escape(string name) => SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : "@" + name;

    public static WorkspaceEdit ToEdit(IEnumerable<(SourceSpan Span, string Text)> edits) => new(edits
        .GroupBy(edit => Conversions.ToUri(edit.Span.Path))
        .ToDictionary(group => group.Key, group => group.Select(edit => new TextEdit(edit.Span.Text.ToRange(edit.Span.Span), edit.Text)).ToList()));

    public static TextSpan NameAt(SourceText text, int position)
    {
        var (start, end) = (position, position);
        while (start > 0 && SyntaxFacts.IsIdentifierPartCharacter(text[start - 1])) start--;
        while (end < text.Length && SyntaxFacts.IsIdentifierPartCharacter(text[end])) end++;
        return TextSpan.FromBounds(start, end);
    }
}
