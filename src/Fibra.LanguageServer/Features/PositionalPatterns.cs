using Fibra.LanguageServer.Workspaces;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Fibra.LanguageServer.Features;

/// <summary>
/// The name in "todo is (Id: 3, _)". It belongs to the Deconstruct method that a record gets from its parameters, so Roslyn
/// doesn't count it as a use of the record's property. A property that the record declares itself is a name of its own.
/// </summary>
internal static class PositionalPatterns
{
    /// <summary>What the record declares for a name in a pattern. Other symbols stay as they are.</summary>
    public static ISymbol? ToDeclared(ISymbol? symbol)
    {
        if (symbol is not IParameterSymbol { ContainingSymbol: IMethodSymbol method } || !IsFromRecord(method)) return symbol;
        return method.ContainingType.GetMembers(symbol.Name).FirstOrDefault(IsFromParameter)
            ?? method.ContainingType.InstanceConstructors.SelectMany(constructor => constructor.Parameters).FirstOrDefault(p => p.Name == symbol.Name && IsOfRecord(p)) ?? symbol;
    }

    public static async Task<List<SourceSpan>> UsesAsync(Snapshot snapshot, ISymbol symbol, CancellationToken cancel)
    {
        var found = new List<SourceSpan>();
        if (!IsDeconstructed(symbol)) return found;
        foreach (var document in snapshot.Solution.Projects.SelectMany(project => project.Documents))
        {
            if (await document.GetSyntaxRootAsync(cancel) is not { } root) continue;
            var names = root.DescendantNodes().OfType<PositionalPatternClauseSyntax>().SelectMany(clause => clause.Subpatterns)
                .Select(pattern => pattern.NameColon?.Name).OfType<IdentifierNameSyntax>().Where(name => name.Identifier.ValueText == symbol.Name).ToList();
            if (names.Count == 0 || await document.GetSemanticModelAsync(cancel) is not { } model) continue;
            found.AddRange(names.Where(name => model.GetSymbolInfo(name, cancel).Symbol is { ContainingSymbol: IMethodSymbol method } && IsFromRecord(method)
                    && IsSame(method.ContainingType, symbol.ContainingType))
                .Select(name => SymbolFinding.ToSource(snapshot, name.GetLocation())).OfType<SourceSpan>());
        }
        return found;
    }

    /// <summary>Whether it's a property of a record that also is one of its parameters, or that parameter.</summary>
    private static bool IsDeconstructed(ISymbol symbol) =>
        (IsFromParameter(symbol) || symbol is IParameterSymbol parameter && IsOfRecord(parameter))
        && symbol.ContainingType.GetMembers("Deconstruct").OfType<IMethodSymbol>().Any(IsFromRecord);

    private static bool IsFromParameter(ISymbol symbol) => symbol is IPropertySymbol { ContainingType.IsRecord: true } && IsDeclaredBy<ParameterSyntax>(symbol);

    private static bool IsOfRecord(IParameterSymbol parameter) =>
        parameter.ContainingSymbol is IMethodSymbol { MethodKind: MethodKind.Constructor, ContainingType.IsRecord: true } constructor && IsDeclaredBy<RecordDeclarationSyntax>(constructor);

    private static bool IsDeclaredBy<T>(ISymbol symbol) => symbol.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax() is T);

    private static bool IsFromRecord(IMethodSymbol method) => method is { Name: "Deconstruct", IsImplicitlyDeclared: true, ContainingType.IsRecord: true };

    /// <summary>By where it's declared, because each project has symbols of its own.</summary>
    private static bool IsSame(INamedTypeSymbol one, INamedTypeSymbol other) =>
        one.Locations.Select(PlaceOf).Intersect(other.Locations.Select(PlaceOf)).Any();

    private static (string?, int) PlaceOf(Location location) => (location.SourceTree?.FilePath, location.SourceSpan.Start);
}
