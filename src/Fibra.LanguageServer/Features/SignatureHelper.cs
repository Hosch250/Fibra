using System.Collections.Immutable;
using Fibra.LanguageServer.Protocol;
using Fibra.LanguageServer.Workspaces;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Fibra.LanguageServer.Features;

/// <summary>The parameters of the call that the caret is in. Roslyn has this too, but not for others to use.</summary>
internal static class SignatureHelper
{
    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.MinimallyQualifiedFormat;
    private static readonly SymbolDisplayFormat ParameterFormat = TypeFormat.WithParameterOptions(TypeFormat.ParameterOptions
        | SymbolDisplayParameterOptions.IncludeDefaultValue | SymbolDisplayParameterOptions.IncludeParamsRefOut | SymbolDisplayParameterOptions.IncludeName);

    public static async Task<SignatureHelp?> GetAsync(Snapshot snapshot, CsxFile file, int position, CancellationToken cancel)
    {
        var document = snapshot.DocumentOf(file);
        if (file.ToCode(position) is not { } inCode || await document.GetSyntaxRootAsync(cancel) is not { } root || ArgumentsAt(root, inCode) is not { } arguments) return null;
        // The lowering writes calls too, for elements.
        if (file.Code.ToCopiedSource(arguments.OpenParenToken.Span) is null || await document.GetSemanticModelAsync(cancel) is not { } model) return null;

        var methods = MethodsOf(arguments, model, cancel);
        if (methods.Count == 0) return null;
        var active = ActiveOf(methods, arguments, model, cancel);
        var signatures = methods.Select(method => SignatureOf(method, ParameterAt(method, arguments, inCode))).ToList();
        return new(signatures, active, signatures[active].ActiveParameter);
    }

    /// <summary>The innermost, unless the caret is in the block of a lambda that is passed to it.</summary>
    private static ArgumentListSyntax? ArgumentsAt(SyntaxNode root, int position)
    {
        var token = root.FindToken(position);
        if (position <= token.SpanStart) token = token.GetPreviousToken();
        return token.Parent?.AncestorsAndSelf().TakeWhile(node => node is not BlockSyntax).OfType<ArgumentListSyntax>()
            .FirstOrDefault(list => list.OpenParenToken.Span.End <= position && (list.CloseParenToken.IsMissing || position <= list.CloseParenToken.SpanStart));
    }

    private static List<IMethodSymbol> MethodsOf(ArgumentListSyntax arguments, SemanticModel model, CancellationToken cancel)
    {
        IEnumerable<IMethodSymbol> methods = arguments.Parent switch
        {
            InvocationExpressionSyntax call => Called(call.Expression),
            BaseObjectCreationExpressionSyntax creation => Constructors(model.GetTypeInfo(creation, cancel).Type),
            PrimaryConstructorBaseTypeSyntax type => Constructors(model.GetTypeInfo(type.Type, cancel).Type),
            ConstructorInitializerSyntax { Parent: ConstructorDeclarationSyntax constructor } initializer
                when model.GetDeclaredSymbol(constructor, cancel)?.ContainingType is { } type =>
                Constructors(initializer.ThisOrBaseKeyword.IsKind(SyntaxKind.BaseKeyword) ? type.BaseType : type),
            _ => [],
        };
        return [.. methods.Where(method => model.IsAccessible(arguments.SpanStart, method)).OrderBy(method => method.Parameters.Length)];

        IEnumerable<IMethodSymbol> Called(ExpressionSyntax expression)
        {
            var group = model.GetMemberGroup(expression, cancel).OfType<IMethodSymbol>().ToList();
            return group.Count > 0 ? group : model.GetTypeInfo(expression, cancel).Type is INamedTypeSymbol { DelegateInvokeMethod: { } invoke } ? [invoke] : [];
        }
    }

    private static ImmutableArray<IMethodSymbol> Constructors(ITypeSymbol? type) => (type as INamedTypeSymbol)?.InstanceConstructors ?? [];

    /// <summary>The one that C# picks. While there's none, the first that takes as many arguments.</summary>
    private static int ActiveOf(List<IMethodSymbol> methods, ArgumentListSyntax arguments, SemanticModel model, CancellationToken cancel)
    {
        var picked = model.GetSymbolInfo(arguments.Parent!, cancel).Symbol?.OriginalDefinition;
        var index = methods.FindIndex(method => SymbolEqualityComparer.Default.Equals(method.OriginalDefinition, picked));
        if (index < 0) index = methods.FindIndex(method => method.Parameters.Length >= arguments.Arguments.Count || method.Parameters is [.., { IsParams: true }]);
        return Math.Max(index, 0);
    }

    /// <summary>After the last parameter, if there are too many arguments.</summary>
    private static int ParameterAt(IMethodSymbol method, ArgumentListSyntax arguments, int position)
    {
        var index = arguments.Arguments.GetSeparators().Count(comma => comma.Span.End <= position);
        if (index < arguments.Arguments.Count && arguments.Arguments[index].NameColon is { } name
            && method.Parameters.FirstOrDefault(p => p.Name == name.Name.Identifier.ValueText) is { } named) return named.Ordinal;
        return Math.Min(index, method.Parameters is [.., { IsParams: true }] ? method.Parameters.Length - 1 : method.Parameters.Length);
    }

    private static SignatureInformation SignatureOf(IMethodSymbol method, int parameter)
    {
        var documented = method.ReducedFrom ?? method.OriginalDefinition;
        var parameters = method.Parameters.Select(p => new ParameterInformation(p.ToDisplayString(ParameterFormat), Text(Documentation.ParameterOf(documented, p.Name)))).ToList();
        var label = $"{NameOf(method)}({string.Join(", ", parameters.Select(p => p.Label))})";
        return new(label, Text(Documentation.SummaryOf(documented)), parameters, parameter);
    }

    private static string NameOf(IMethodSymbol method) => method.MethodKind switch
    {
        MethodKind.Constructor => method.ContainingType.ToDisplayString(TypeFormat),
        MethodKind.DelegateInvoke => $"{method.ReturnType.ToDisplayString(TypeFormat)} {method.ContainingType.ToDisplayString(TypeFormat)}",
        _ => $"{method.ReturnType.ToDisplayString(TypeFormat)} {method.Name}{TypeArgumentsOf(method)}",
    };

    private static string TypeArgumentsOf(IMethodSymbol method) =>
        method.IsGenericMethod ? $"<{string.Join(", ", method.TypeArguments.Select(t => t.ToDisplayString(TypeFormat)))}>" : "";

    private static MarkupContent? Text(string? markdown) => markdown is null ? null : new(markdown);
}
