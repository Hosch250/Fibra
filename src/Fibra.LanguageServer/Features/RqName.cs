using Microsoft.CodeAnalysis;

namespace Fibra.LanguageServer.Features;

/// <summary>
/// The name that Visual Studio gives a symbol when it tells others about a rename, such as
/// "Prop(Agg(NsName(App),AggName(Todo,TypeVarCnt(0))),PropName(Title),TypeVarCnt(0),Params())". Roslyn has code for it, but
/// not for others to use. Null for what has no such name, such as a local variable.
/// </summary>
internal static class RqName
{
    public static string? Of(ISymbol symbol) => symbol switch
    {
        INamespaceSymbol space => $"Ns({string.Join(',', Namespaces(space))})",
        INamedTypeSymbol type => OfType(type),
        IFieldSymbol => $"Membvar({OfType(symbol.ContainingType)},MembvarName({symbol.Name}))",
        IEventSymbol @event => $"Event({OfType(symbol.ContainingType)},{Member("EventName", symbol, @event.ExplicitInterfaceImplementations)})",
        IPropertySymbol property => $"Prop({OfType(symbol.ContainingType)},{Member("PropName", symbol, property.ExplicitInterfaceImplementations)},{Parameters(0, property.Parameters)})",
        IMethodSymbol { MethodKind: MethodKind.Ordinary or MethodKind.ExplicitInterfaceImplementation } method =>
            $"Meth({OfType(symbol.ContainingType)},{Member("MethName", symbol, method.ExplicitInterfaceImplementations)},{Parameters(method.Arity, method.Parameters)})",
        _ => null,
    };

    private static IEnumerable<string> Namespaces(INamespaceSymbol? space) =>
        space is null or { IsGlobalNamespace: true } ? [] : [.. Namespaces(space.ContainingNamespace), $"NsName({space.Name})"];

    private static string OfType(INamedTypeSymbol type) =>
        $"Agg({string.Join(',', [.. Namespaces(type.ContainingNamespace), .. WithContaining(type).Select(t => $"AggName({t.Name},TypeVarCnt({t.Arity}))")])})";

    private static IEnumerable<INamedTypeSymbol> WithContaining(INamedTypeSymbol type) =>
        type.ContainingType is { } outer ? [.. WithContaining(outer), type] : [type];

    private static string Member(string kind, ISymbol symbol, IEnumerable<ISymbol> implemented) => implemented.FirstOrDefault() is { } member
        ? $"IntfExplName({Used(member.ContainingType)},{kind}({symbol.Name}))" : $"{kind}({symbol.Name})";

    private static string Parameters(int typeParameters, IEnumerable<IParameterSymbol> parameters) =>
        $"TypeVarCnt({typeParameters}),Params({string.Join(',', parameters.Select(p => $"Param({OfParameter(p)})"))})";

    private static string OfParameter(IParameterSymbol parameter) =>
        parameter.RefKind is RefKind.Ref or RefKind.Out ? $"ParamMod({parameter.RefKind},{Used(parameter.Type)})" : Used(parameter.Type);

    /// <summary>A type with its type arguments.</summary>
    private static string Used(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => $"Array({array.Rank},{Used(array.ElementType)})",
        IPointerTypeSymbol pointer => $"Ptr({Used(pointer.PointedAtType)})",
        ITypeParameterSymbol => $"TyVar({type.Name})",
        IDynamicTypeSymbol => "AggType(Agg(NsName(System),AggName(Object,TypeVarCnt(0))),TypeParams())",
        INamedTypeSymbol named => $"AggType({OfType(named)},TypeParams({string.Join(',', WithContaining(named).SelectMany(t => t.TypeArguments).Select(Used))}))",
        _ => type.Name,
    };
}
