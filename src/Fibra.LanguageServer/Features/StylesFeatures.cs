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
            ? [.. file.UsesOf(owner), .. await file.CompositionsOfAsync(snapshot, owner, cancel)] : [];

    /// <summary>Where C# and "composes" use the name at a position. The editor finds the rest of the CSS file itself, but it doesn't know what's composed.</summary>
    public static async Task<List<SourceSpan>> UsesElsewhereAsync(Snapshot snapshot, StylesFile file, int position, CancellationToken cancel)
    {
        if (await file.NameAtAsync(snapshot, position, cancel) is not var (owner, name, _, isComposition)) return [];
        return [
            .. isComposition ? owner.UsesOf(name) : [],
            .. await owner.CompositionsOfAsync(snapshot, name, cancel),
            .. await SymbolFinding.ReferencesAsync(snapshot, await owner.ConstantsOfAsync(snapshot, name, cancel), cancel)];
    }

    /// <summary>What "composes" refers to at a position. The rest of CSS has no definitions elsewhere.</summary>
    public static async Task<SourceSpan?> ComposedAsync(Snapshot snapshot, StylesFile file, int position, CancellationToken cancel)
    {
        if (await file.SourceAtAsync(snapshot, position, cancel) is { } source) return new(source.Path, source.Text, default);
        return await file.NameAtAsync(snapshot, position, cancel) is { IsComposition: true } composed ? composed.File.SpanOf(composed.Name) : null;
    }

    /// <summary>What a build reports.</summary>
    public static async Task<List<Diagnostic>> DiagnoseAsync(Snapshot snapshot, StylesFile file, CancellationToken cancel) =>
        [.. StylesWriter.Write(file.Path, file.Text.ToString(), file.Project.Settings, file.Css.Compositions.Count == 0 ? [] : await file.ClassesOfProjectAsync(snapshot, cancel)).Diagnostics
            .Select(d => new Diagnostic(file.Text.ToRange(d.Span), DiagnosticSeverity.Error, d.Id, "csx", d.Message)), .. MissingFiles(file)];

    /// <summary>What CheckCssUrls in Fibra.Build reports.</summary>
    private static IEnumerable<Diagnostic> MissingFiles(StylesFile file) =>
        from url in CssUrl.In(file.Text.ToString())
        let error = url.FindError(file.Project.Settings.Directory, Path.GetDirectoryName(file.Path)!, File.Exists)
        where error is not null
        select new Diagnostic(file.Text.ToRange(new(url.Start, url.Length)), DiagnosticSeverity.Warning, CssUrl.MissingFile, "csx", error);
}
