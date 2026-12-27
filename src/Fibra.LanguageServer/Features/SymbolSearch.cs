using System.Runtime.CompilerServices;
using Fibra.Compiler;
using Fibra.LanguageServer.Protocol;
using Fibra.LanguageServer.Workspaces;

namespace Fibra.LanguageServer.Features;

/// <summary>Finds declarations in all .csxm files by a part of their name. The editors' C# support does it for .cs files.</summary>
internal static class SymbolSearch
{
    /// <summary>An editor asks at every letter, and few files change in between.</summary>
    private static readonly ConditionalWeakTable<LoweringResult, List<SymbolInformation>> Known = [];

    public static List<SymbolInformation> Find(Snapshot snapshot, string query, CancellationToken cancel) =>
        [.. snapshot.Files.Values.OrderBy(file => file.Path, Snapshot.PathComparer)
            .SelectMany(file => Known.GetValue(file.Lowered, _ => SymbolsIn(snapshot, file, cancel)))
            .Where(symbol => Matches(symbol.Name, query))];

    private static List<SymbolInformation> SymbolsIn(Snapshot snapshot, CsxFile file, CancellationToken cancel)
    {
        var uri = Conversions.ToUri(file.Path);
        return [.. Flatten(Outline.Of(file.Text, file.Lowered.Syntax, snapshot.ProjectOf(file).ParseOptions, cancel), null)];

        IEnumerable<SymbolInformation> Flatten(IEnumerable<DocumentSymbol> symbols, string? container) => symbols.SelectMany(symbol =>
            Flatten(symbol.Children, symbol.Name).Prepend(new(symbol.Name, symbol.Kind, new(uri, symbol.SelectionRange), container)));
    }

    /// <summary>The letters in their order, with others in between, as the protocol recommends: the editor sorts and filters again.</summary>
    private static bool Matches(string name, string query)
    {
        var found = 0;
        foreach (var c in name)
            if (found < query.Length && char.ToUpperInvariant(c) == char.ToUpperInvariant(query[found])) found++;
        return found == query.Length;
    }
}
