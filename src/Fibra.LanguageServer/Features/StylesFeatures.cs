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
    /// <summary>The first use of a class name, the "@keyframes" of an animation, or the start of the file for the class that has the constants. Null for other symbols.</summary>
    public static async Task<SourceSpan?> DefinitionAsync(Snapshot snapshot, ISymbol symbol, CancellationToken cancel)
    {
        if (await StylesFile.OfAsync(snapshot, symbol, cancel) is not { } file) return null;
        if (symbol is INamedTypeSymbol) return new(file.Path, file.Text, default);
        return file.OwnerOf(symbol) is { } use ? file.SpanOf(use) : null;
    }

    /// <summary>Where the CSS file has the name of a constant. Nothing for other symbols.</summary>
    public static async Task<List<SourceSpan>> UsesInCssAsync(Snapshot snapshot, ISymbol symbol, CancellationToken cancel) =>
        symbol is IFieldSymbol && await StylesFile.OfAsync(snapshot, symbol, cancel) is { } file && file.OwnerOf(symbol) is { } owner
            ? [.. file.UsesOf(owner)] : [];

    /// <summary>Where C# uses the name at a position. The editor finds those in the CSS file itself.</summary>
    public static async Task<List<SourceSpan>> UsesInCodeAsync(Snapshot snapshot, StylesFile file, int position, CancellationToken cancel) =>
        file.NameAt(position) is { } use ? await SymbolFinding.ReferencesAsync(snapshot, await file.ConstantsOfAsync(snapshot, use, cancel), cancel) : [];

    /// <summary>What a build reports.</summary>
    public static List<Diagnostic> Diagnose(StylesFile file) =>
        [.. StylesWriter.Write(file.Path, file.Text.ToString(), file.Project.Settings).Diagnostics
            .Select(d => new Diagnostic(file.Text.ToRange(d.Span), DiagnosticSeverity.Error, d.Id, "csx", d.Message)), .. MissingFiles(file)];

    /// <summary>What CheckCssUrls in Fibra.Build reports.</summary>
    private static IEnumerable<Diagnostic> MissingFiles(StylesFile file) =>
        from url in CssUrl.In(file.Text.ToString())
        let error = url.FindError(file.Project.Settings.Directory, Path.GetDirectoryName(file.Path)!, File.Exists)
        where error is not null
        select new Diagnostic(file.Text.ToRange(new(url.Start, url.Length)), DiagnosticSeverity.Warning, CssUrl.MissingFile, "csx", error);
}
