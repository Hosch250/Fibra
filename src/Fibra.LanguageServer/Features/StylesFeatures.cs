using Fibra.Compiler.Css;
using Fibra.LanguageServer.Protocol;
using Fibra.LanguageServer.Workspaces;
using Microsoft.CodeAnalysis;
using Diagnostic = Fibra.LanguageServer.Protocol.Diagnostic;
using DiagnosticSeverity = Fibra.LanguageServer.Protocol.DiagnosticSeverity;

namespace Fibra.LanguageServer.Features;

/// <summary>What connects a .module.css file with the C# that uses it (spec 5.12). The rest of CSS is left to the editor.</summary>
internal static class StylesFeatures
{
    /// <summary>The first use of the class name, or the start of the file for the class that has the constants. Null for other symbols.</summary>
    public static async Task<SourceSpan?> DefinitionAsync(Snapshot snapshot, ISymbol symbol, CancellationToken cancel)
    {
        if (await StylesFile.OfAsync(snapshot, symbol, cancel) is not { } file) return null;
        if (symbol is INamedTypeSymbol) return new(file.Path, file.Text, default);
        return file.OwnerOf(symbol.Name) is { } use ? SpanOf(file, use) : null;
    }

    /// <summary>Where the CSS file has the class of a constant. Nothing for other symbols.</summary>
    public static async Task<List<SourceSpan>> UsesInCssAsync(Snapshot snapshot, ISymbol symbol, CancellationToken cancel) =>
        symbol is IFieldSymbol && await StylesFile.OfAsync(snapshot, symbol, cancel) is { } file && file.OwnerOf(symbol.Name) is { } owner
            ? [.. file.Classes.Where(use => use.Name == owner.Name).Select(use => SpanOf(file, use))] : [];

    /// <summary>Where C# uses the class at a position. The editor finds those in the CSS file itself.</summary>
    public static async Task<List<SourceSpan>> UsesInCodeAsync(Snapshot snapshot, StylesFile file, int position, CancellationToken cancel) =>
        file.ClassAt(position) is { } use ? await SymbolFinding.ReferencesAsync(snapshot, await file.ConstantsOfAsync(snapshot, use.Name, cancel), cancel) : [];

    /// <summary>What a build reports.</summary>
    public static List<Diagnostic> Diagnose(StylesFile file) =>
        [.. StylesWriter.Write(file.Path, file.Text.ToString(), file.Project.Settings).Diagnostics
            .Select(d => new Diagnostic(file.Text.ToRange(d.Span), DiagnosticSeverity.Error, d.Id, "csx", d.Message))];

    private static SourceSpan SpanOf(StylesFile file, CssClass use) => new(file.Path, file.Text, new(use.Start, use.Length));
}
