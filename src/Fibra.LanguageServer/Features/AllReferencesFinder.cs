using Fibra.LanguageServer.Protocol;
using Fibra.LanguageServer.Workspaces;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using SymbolKind = Fibra.LanguageServer.Protocol.SymbolKind;

namespace Fibra.LanguageServer.Features;

/// <summary>
/// Find references that starts in a .cs file, with those in all files. Visual Studio and Rider only show generated code for
/// .csxm files, so they show this list in the place of their own (spec 9.3).
/// </summary>
internal sealed class AllReferencesFinder
{
    private readonly Snapshot _snapshot;
    private readonly string _path;
    private readonly SourceText _text;
    private readonly List<DocumentSymbol> _outline;
    private readonly CodeLines _lines;

    private AllReferencesFinder(Snapshot snapshot, string path, SourceText text, List<DocumentSymbol> outline, CodeLines lines) =>
        (_snapshot, _path, _text, _outline, _lines) = (snapshot, path, text, outline, lines);

    /// <summary>Null when no .csxm or CSS file has the symbol. The editor's own list has more details then.</summary>
    public static async Task<AllReferences?> FindAsync(Snapshot snapshot, string path, Position position, IEnumerable<DocumentItem> unsaved, CancellationToken cancel)
    {
        foreach (var document in unsaved)
            snapshot = await snapshot.WithTextAsync(Conversions.ToPath(document.Uri), SourceText.From(document.Text), cancel);
        if (await CSharpFiles.FindAsync(snapshot, path, position, cancel) is not var (symbol, _)) return null;
        // Editors don't list the declaration, but one in a .csxm file is hard to find without this.
        List<SourceSpan> found = [.. await CSharpFiles.DeclarationsElsewhereAsync(snapshot, symbol, cancel), .. await SymbolFinding.ReferencesAsync(snapshot, symbol, cancel)];
        if (found.All(span => CSharpFiles.IsCSharp(span.Path))) return null;

        var references = new List<Reference>();
        foreach (var inFile in found.GroupBy(span => span.Path, Snapshot.PathComparer).OrderBy(file => file.Key, Snapshot.PathComparer))
        {
            var file = await OpenAsync(snapshot, inFile.Key, inFile.First().Text, cancel);
            references.AddRange(inFile.Select(span => span.Span).Distinct().OrderBy(span => span.Start).Select(file.ReferenceAt));
        }
        return new(NameOf(symbol), references);
    }

    /// <summary>The parameter of a record has the name of its property, because the uses are of that.</summary>
    private static string NameOf(ISymbol symbol)
    {
        var property = symbol is IParameterSymbol { ContainingType.IsRecord: true } ? symbol.ContainingType.GetMembers(symbol.Name).FirstOrDefault() : null;
        return (property ?? symbol).ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat);
    }

    private static async Task<AllReferencesFinder> OpenAsync(Snapshot snapshot, string path, SourceText text, CancellationToken cancel)
    {
        var lines = await CodeLines.OfAsync(snapshot, path, text, cancel);
        if (snapshot.Files.TryGetValue(path, out var file))
            return new(snapshot, path, text, Outline.Of(text, file.Lowered.Syntax, snapshot.ProjectOf(file).ParseOptions, cancel), lines);
        var root = snapshot.DocumentAt(path) is { } document ? await document.GetSyntaxRootAsync(cancel) : null;
        return new(snapshot, path, text, root is CompilationUnitSyntax code ? Outline.Of(text, code) : [], lines);
    }

    private Reference ReferenceAt(TextSpan span)
    {
        var around = Around(_outline, span).ToList();
        var project = _snapshot.Solution.GetProject(_snapshot.Solution.GetDocumentIdsWithFilePath(_path)[0].ProjectId)!;
        return new(new(Conversions.ToUri(_path), _text.ToRange(span)), project.Name,
            around.LastOrDefault(IsType)?.Name, around.FirstOrDefault(symbol => !IsType(symbol) && symbol.Kind != SymbolKind.Namespace)?.Name, _lines.At(span));
    }

    /// <summary>From the outside in.</summary>
    private IEnumerable<DocumentSymbol> Around(List<DocumentSymbol> symbols, TextSpan span) =>
        symbols.FirstOrDefault(symbol => _text.ToSpan(symbol.Range).Contains(span)) is { } around ? Around(around.Children, span).Prepend(around) : [];

    private static bool IsType(DocumentSymbol symbol) => symbol.Kind is SymbolKind.Class or SymbolKind.Struct or SymbolKind.Interface or SymbolKind.Enum;
}
