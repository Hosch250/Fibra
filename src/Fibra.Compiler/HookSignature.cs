using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Fibra.Compiler;

/// <summary>
/// Describes the hooks that a component calls, as React's Fast Refresh does it (spec 6.5). While it stays the same, the
/// component keeps its state in a hot reload. What custom hooks do inside isn't in it, because that's often in another file.
/// </summary>
internal static class HookSignature
{
    public static string Of(SyntaxNode body) => string.Join("; ", body
        .DescendantNodes(node => node is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax))
        .OfType<InvocationExpressionSyntax>().Where(IsHook).Select(Describe));

    private static bool IsHook(InvocationExpressionSyntax call) =>
        NameOf(call) is { Identifier.ValueText: var name } && name.Length > 3 && name.StartsWith("Use", StringComparison.Ordinal) && !char.IsLower(name[3]);

    private static SimpleNameSyntax? NameOf(InvocationExpressionSyntax call) => call.Expression switch
    {
        SimpleNameSyntax name => name,
        MemberAccessExpressionSyntax member => member.Name,
        _ => null,
    };

    /// <summary>With the variables, so that two that change places don't get each other's state.</summary>
    private static string Describe(InvocationExpressionSyntax call) => $"{TargetOf(call)}{Text(call.Expression)}({InitialState(call)})";

    private static string TargetOf(InvocationExpressionSyntax call) => call.Parent switch
    {
        AssignmentExpressionSyntax assignment => Text(assignment.Left) + " = ",
        EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax variable } => variable.Identifier.Text + " = ",
        _ => "",
    };

    /// <summary>Someone who changes it wants to see the new one.</summary>
    private static string InitialState(InvocationExpressionSyntax call)
    {
        var index = NameOf(call)!.Identifier.ValueText switch { "UseState" => 0, "UseReducer" or "UseActionState" => 1, _ => -1 };
        return call.ArgumentList.Arguments.ElementAtOrDefault(index) is { } initial ? Text(initial) : "";
    }

    /// <summary>Without comments and line breaks, which make no difference.</summary>
    private static string Text(SyntaxNode node) => string.Join(" ", node.DescendantTokens().Select(token => token.Text));
}
