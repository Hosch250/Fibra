using Microsoft.CodeAnalysis;

namespace Fibra.Compiler;

/// <summary>
/// Recognizes what Fibra declares, for the generators, the analyzers and the language server. Another library can have
/// a type with the same name, even in a namespace such as Acme.Fibra.
/// </summary>
public static class FibraSymbols
{
    /// <summary>Whether it's one of these types of Fibra.</summary>
    public static bool IsInFibra(this ITypeSymbol? type, params string[] names) =>
        type is { ContainingNamespace: { Name: "Fibra", ContainingNamespace.IsGlobalNamespace: true } } && names.Contains(type.Name);

    public static AttributeData? FindAttribute(this ISymbol symbol, string name) =>
        symbol.GetAttributes().FirstOrDefault(a => a.AttributeClass.IsInFibra(name));

    public static bool HasAttribute(this ISymbol symbol, string name) => symbol.FindAttribute(name) is not null;

    /// <summary>The type of a prop as it was declared. One with a default is an Optional&lt;T&gt; parameter.</summary>
    public static ITypeSymbol WithoutOptional(this ITypeSymbol type) =>
        type.IsInFibra("Optional") && type is INamedTypeSymbol { TypeArguments: [var inner] } ? inner : type;

    /// <summary>The referenced assemblies that can have components.</summary>
    public static IEnumerable<IAssemblySymbol> FibraLibraries(this Compilation compilation) => compilation.SourceModule.ReferencedAssemblySymbols
        .Where(assembly => assembly.Modules.Any(m => m.ReferencedAssemblies.Any(a => a.Name == "Fibra.Core")));

    /// <summary>Those in its namespaces too, but not nested types.</summary>
    public static IEnumerable<INamedTypeSymbol> AllTypes(this INamespaceSymbol space) =>
        space.GetTypeMembers().Concat(space.GetNamespaceMembers().SelectMany(AllTypes));
}
