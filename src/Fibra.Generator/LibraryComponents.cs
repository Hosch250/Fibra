using System.Runtime.CompilerServices;
using Fibra.Compiler;
using Microsoft.CodeAnalysis;

namespace Fibra.Generator;

/// <summary>Finds the components in referenced assemblies that code here needs to know more about.</summary>
public static class LibraryComponents
{
    private static readonly ConditionalWeakTable<IAssemblySymbol, HtmlCatalog> Catalogs = new();

    public static ComponentIndex Find(Compilation compilation)
    {
        var html = compilation.SourceModule.ReferencedAssemblySymbols.FirstOrDefault(a => a.Name == "Fibra.Html");
        return new(compilation.FibraLibraries().SelectMany(PublicTypes).Select(Signature).OfType<ComponentSignature>(),
            html is null ? null : Catalogs.GetValue(html, ReadCatalog));
    }

    private static HtmlCatalog ReadCatalog(IAssemblySymbol assembly)
    {
        if (assembly.GetTypeByMetadataName("Fibra.Html") is not { } html) return new(new Dictionary<string, string>(), new Dictionary<string, HashSet<string>>());
        var elements = html.GetMembers().OfType<IMethodSymbol>().Where(m => m is { DeclaredAccessibility: Accessibility.Public, ReturnType.Name: "Element", Parameters: [{ Name: "props" }, ..] });
        var props = html.GetTypeMembers().Where(t => t.Name.EndsWith("Props", StringComparison.Ordinal));
        return new(elements.ToDictionary(m => m.Name, m => m.Parameters[0].Type.Name), props.ToDictionary(t => t.Name, AttributesOf));
    }

    private static HashSet<string> AttributesOf(INamedTypeSymbol props)
    {
        var names = new HashSet<string>();
        for (var type = props; type is not null; type = type.BaseType)
            names.UnionWith(type.GetMembers().OfType<IPropertySymbol>().Where(p => p is { IsIndexer: false, SetMethod: not null, DeclaredAccessibility: Accessibility.Public }).Select(p => p.Name));
        return names;
    }

    /// <summary>The generated classes that [Lazy] components are reached through.</summary>
    public static IEnumerable<(INamedTypeSymbol Type, string Component)> LazyEntries(Compilation compilation) =>
        from assembly in compilation.FibraLibraries()
        where assembly.HasAttribute("LazyAssemblyAttribute")
        from type in PublicTypes(assembly)
        let component = LazyComponent(type)
        where component is not null
        select (type, component);

    private static IEnumerable<INamedTypeSymbol> PublicTypes(IAssemblySymbol assembly) =>
        assembly.GlobalNamespace.AllTypes().Where(type => type.DeclaredAccessibility == Accessibility.Public);

    /// <summary>Null when the type isn't a component.</summary>
    private static ComponentSignature? Signature(INamedTypeSymbol type)
    {
        var name = LazyComponent(type) ?? type.Name;
        if (name == type.Name && !type.HasAttribute("ComponentAttribute")) return null;
        if (type.GetMembers("Create").OfType<IMethodSymbol>().FirstOrDefault()?.Parameters is not { } parameters) return null;
        var rest = parameters.FirstOrDefault(p => p.HasAttribute("RestAttribute"));

        var kind = rest is null ? RestKind.None : rest.Type.Name == "Props" ? RestKind.Component : RestKind.Intrinsic;
        var props = parameters.Where(p => p.Name != rest?.Name && p.Name != "key").Select(p => p.Name).ToList();
        var children = parameters.FirstOrDefault(p => p.Name == "children") is { } parameter ? parameter.Type.WithoutOptional() : null;
        var callbacks = parameters.Where(p => p.Type.WithoutOptional() is INamedTypeSymbol { Name: "Action", Arity: 1, ContainingNamespace.Name: "System" });
        return new(name, props, rest is null ? "" : "@" + rest.Name, kind, rest?.Type.Name ?? "",
            ChildrenFunction: children?.TypeKind == TypeKind.Delegate ? children.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat).TrimEnd('?') : null,
            Callbacks: [.. callbacks.Select(p => p.Name)]);
    }

    /// <summary>The component's name when the type is its lazy entry.</summary>
    private static string? LazyComponent(INamedTypeSymbol type) =>
        type.FindAttribute("LazyEntryAttribute")?.ConstructorArguments[0].Value as string;
}
