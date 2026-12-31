using Fibra.Compiler;
using Fibra.LanguageServer.Protocol;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using SymbolKind = Fibra.LanguageServer.Protocol.SymbolKind;

namespace Fibra.LanguageServer.Features;

/// <summary>What a file declares: its components with their functions, and its types with their members.</summary>
internal sealed class Outline
{
    private readonly SourceText _source;

    private Outline(SourceText source) => _source = source;

    public static List<DocumentSymbol> Of(SourceText source, CodeSyntax code, CSharpParseOptions options, CancellationToken cancel) =>
        new Outline(source).Symbols(TopLevelCode.Parse(CodeWithoutMarkup.Of(source, code), options, cancel).Members);

    /// <summary>The same for a .cs file.</summary>
    public static List<DocumentSymbol> Of(SourceText source, CompilationUnitSyntax code) => new Outline(source).Symbols(code.Members);

    private List<DocumentSymbol> Symbols(IEnumerable<SyntaxNode> nodes) => [.. nodes.SelectMany(SymbolsOf)];

    private IEnumerable<DocumentSymbol> SymbolsOf(SyntaxNode node) => node switch
    {
        GlobalStatementSyntax { Statement: LocalFunctionStatementSyntax f } => SymbolsOf(f),
        // An extension block has no name.
        TypeDeclarationSyntax { Identifier.ValueText: "" } t => Symbols(t.Members),
        BaseTypeDeclarationSyntax t => Symbol(t, t.Identifier, KindOf(t), TextOf((t as TypeDeclarationSyntax)?.ParameterList), Symbols(MembersOf(t))),
        BaseNamespaceDeclarationSyntax n => [new(n.Name.ToString(), SymbolKind.Namespace, RangeOf(n.Span), RangeOf(n.Name.Span), null, Symbols(n.Members))],
        BaseFieldDeclarationSyntax f => f.Declaration.Variables.SelectMany(v => Symbol(v, v.Identifier, KindOf(f), f.Declaration.Type.ToString())),
        PropertyDeclarationSyntax p => Symbol(p, p.Identifier, SymbolKind.Property, p.Type.ToString()),
        EventDeclarationSyntax e => Symbol(e, e.Identifier, SymbolKind.Event, e.Type.ToString()),
        EnumMemberDeclarationSyntax m => Symbol(m, m.Identifier, SymbolKind.EnumMember, null),
        _ => FunctionsOf(node),
    };

    private IEnumerable<DocumentSymbol> FunctionsOf(SyntaxNode node) => node switch
    {
        LocalFunctionStatementSyntax f => Symbol(f, f.Identifier, SymbolKind.Function, TextOf(f.ParameterList), FunctionsIn(f)),
        // Roslyn reads some components as methods.
        MethodDeclarationSyntax m => Symbol(m, m.Identifier, m.Parent is TypeDeclarationSyntax ? SymbolKind.Method : SymbolKind.Function, TextOf(m.ParameterList), FunctionsIn(m)),
        ConstructorDeclarationSyntax c => Symbol(c, c.Identifier, SymbolKind.Constructor, TextOf(c.ParameterList), FunctionsIn(c)),
        DelegateDeclarationSyntax d => Symbol(d, d.Identifier, SymbolKind.Function, TextOf(d.ParameterList)),
        _ => [],
    };

    /// <summary>Nothing for one whose name isn't there yet. Editors don't accept that.</summary>
    private IEnumerable<DocumentSymbol> Symbol(SyntaxNode node, SyntaxToken name, SymbolKind kind, string? detail, List<DocumentSymbol>? children = null) =>
        name.ValueText == "" ? [] : [new(name.ValueText, kind, RangeOf(node.Span), RangeOf(name.Span), detail, children ?? [])];

    /// <summary>The local functions, without those inside of them.</summary>
    private List<DocumentSymbol> FunctionsIn(SyntaxNode function) =>
        Symbols(function.DescendantNodes(node => node == function || node is not LocalFunctionStatementSyntax).OfType<LocalFunctionStatementSyntax>());

    private static IEnumerable<SyntaxNode> MembersOf(BaseTypeDeclarationSyntax type) => type switch
    {
        EnumDeclarationSyntax e => e.Members,
        TypeDeclarationSyntax t => t.Members,
        _ => [],
    };

    private static SymbolKind KindOf(BaseFieldDeclarationSyntax field) =>
        field is EventFieldDeclarationSyntax ? SymbolKind.Event : field.Modifiers.Any(SyntaxKind.ConstKeyword) ? SymbolKind.Constant : SymbolKind.Field;

    private static SymbolKind KindOf(BaseTypeDeclarationSyntax type) => type.Kind() switch
    {
        SyntaxKind.InterfaceDeclaration => SymbolKind.Interface,
        SyntaxKind.EnumDeclaration => SymbolKind.Enum,
        SyntaxKind.StructDeclaration or SyntaxKind.RecordStructDeclaration => SymbolKind.Struct,
        _ => SymbolKind.Class,
    };

    /// <summary>On one line, as "(string title, int start = 0)".</summary>
    private static string? TextOf(ParameterListSyntax? parameters) =>
        parameters is null ? null : $"({string.Join(", ", parameters.Parameters.Select(p => p.NormalizeWhitespace().ToString()))})";

    private Protocol.Range RangeOf(TextSpan span) => _source.ToRange(span);
}
