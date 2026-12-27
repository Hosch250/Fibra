using System.Text.RegularExpressions;
using Fibra.Compiler;
using Fibra.LanguageServer.Protocol;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Fibra.LanguageServer.Features;

/// <summary>
/// The parts of a file that can be folded. An editor asks for all of them here and then doesn't look at the indentation or
/// at #region itself.
/// </summary>
internal sealed partial class Folding
{
    private readonly SourceText _source;
    private readonly CSharpParseOptions _options;
    /// <summary>By the first line, because an editor has one arrow for each. The longest wins.</summary>
    private readonly SortedDictionary<int, FoldingRange> _found = [];

    private Folding(SourceText source, CSharpParseOptions options) => (_source, _options) = (source, options);

    public static List<FoldingRange> Of(SourceText source, CodeSyntax code, CSharpParseOptions options)
    {
        var folding = new Folding(source, options);
        folding.AddUsings(code);
        folding.AddCode(code);
        foreach (var element in code.Elements) folding.AddElement(element);
        return [.. folding._found.Values];
    }

    private void AddUsings(CodeSyntax code)
    {
        var usings = TopLevelCode.Parse(CodeWithoutMarkup.Of(_source, code), _options).Usings.ToList();
        if (usings.Count > 0) Add(LineOf(usings[0].SpanStart), LineOf(usings[^1].Span.End), FoldingRange.Imports);
    }

    private void AddElement(MarkupElement element)
    {
        // Without a close tag, it reaches to the end of the file while the user types.
        if (element.CloseNameSpan is { } close)
        {
            AddUntil(LineOf(element.Span.Start), close.Start - 2);
            AddMarkupComments(element, close.Start - 2);
        }
        else if (element.Span.End == element.OpenTagEnd) AddUntil(LineOf(element.Span.Start), element.Span.End - 2);

        foreach (var hole in element.Attributes.Select(a => a.Value).Concat(element.Children).OfType<MarkupHole>())
        {
            AddUntil(LineOf(hole.Span.Start), hole.Span.End - 1);
            AddCode(hole.Code);
        }
    }

    /// <summary>The tree leaves out holes with only a comment, so they're between its children.</summary>
    private void AddMarkupComments(MarkupElement element, int end)
    {
        var start = element.OpenTagEnd;
        foreach (var next in element.Children.Select(child => child.Span).Append(new(end, 0)))
        {
            foreach (Match hole in Hole().Matches(_source.ToString(TextSpan.FromBounds(start, next.Start))))
                Add(LineOf(start + hole.Index), LineOf(start + hole.Index + hole.Length), FoldingRange.Comment);
            start = next.End;
        }
    }

    /// <summary>From the C# itself, without what's in its elements.</summary>
    private void AddCode(CodeSyntax code)
    {
        if (code.Parts.Count == 0) return;
        var tokens = SyntaxFactory.ParseTokens(CodeWithoutMarkup.Of(_source, code), initialTokenPosition: code.Parts[0].Span.Start, options: _options).ToList();
        AddBrackets(tokens);
        var trivia = tokens.SelectMany(token => token.LeadingTrivia.Concat(token.TrailingTrivia)).ToList();
        AddRegions(trivia);
        AddComments(trivia);
    }

    private void AddBrackets(List<SyntaxToken> tokens)
    {
        var open = new Stack<(SyntaxKind Close, int Line)>();
        for (var i = 0; i < tokens.Count; i++)
        {
            var kind = tokens[i].Kind();
            if (ClosingOf(kind) is { } close) open.Push((close, FirstLineOf(tokens, i)));
            // A bracket that nothing closes is skipped.
            else if (open.Any(o => o.Close == kind))
            {
                while (open.Peek().Close != kind) open.Pop();
                AddUntil(open.Pop().Line, tokens[i].SpanStart);
            }
        }
    }

    private static SyntaxKind? ClosingOf(SyntaxKind open) => open switch
    {
        SyntaxKind.OpenBraceToken => SyntaxKind.CloseBraceToken,
        SyntaxKind.OpenParenToken => SyntaxKind.CloseParenToken,
        SyntaxKind.OpenBracketToken => SyntaxKind.CloseBracketToken,
        _ => null,
    };

    /// <summary>With a "{" on a line of its own, what it belongs to is on the line before.</summary>
    private int FirstLineOf(List<SyntaxToken> tokens, int open)
    {
        var line = LineOf(tokens[open].SpanStart);
        if (open == 0 || !tokens[open].IsKind(SyntaxKind.OpenBraceToken)) return line;
        var before = tokens[open - 1];
        var isBlock = before.Kind() is SyntaxKind.SemicolonToken or SyntaxKind.OpenBraceToken or SyntaxKind.CloseBraceToken;
        return !isBlock && LineOf(before.Span.End) == line - 1 ? line - 1 : line;
    }

    private void AddRegions(List<SyntaxTrivia> trivia)
    {
        var open = new Stack<int>();
        foreach (var directive in trivia)
        {
            if (directive.IsKind(SyntaxKind.RegionDirectiveTrivia)) open.Push(LineOf(directive.SpanStart));
            else if (directive.IsKind(SyntaxKind.EndRegionDirectiveTrivia) && open.Count > 0) Add(open.Pop(), LineOf(directive.SpanStart), FoldingRange.Region);
        }
    }

    /// <summary>Comments on lines that follow each other are one.</summary>
    private void AddComments(List<SyntaxTrivia> trivia)
    {
        (int First, int Last)? group = null;
        foreach (var comment in trivia.Where(IsComment))
        {
            var span = comment.FullSpan;
            // A documentation comment includes its line break.
            var (first, last) = (LineOf(span.Start), LineOf(Math.Max(span.Start, span.End - 1)));
            if (!string.IsNullOrWhiteSpace(TextBefore(span.Start))) continue;
            if (group is { } before && before.Last == first - 1) group = (before.First, last);
            else
            {
                AddGroup();
                group = (first, last);
            }
        }
        AddGroup();

        void AddGroup()
        {
            if (group is var (first, last)) Add(first, last, FoldingRange.Comment);
        }
    }

    private static bool IsComment(SyntaxTrivia trivia) => trivia.Kind() is SyntaxKind.SingleLineCommentTrivia or SyntaxKind.MultiLineCommentTrivia
        or SyntaxKind.SingleLineDocumentationCommentTrivia or SyntaxKind.MultiLineDocumentationCommentTrivia;

    /// <summary>The line of a "}" stays visible, if nothing else is in front of it.</summary>
    private void AddUntil(int first, int close) => Add(first, Closers().IsMatch(TextBefore(close)) ? LineOf(close) - 1 : LineOf(close), null);

    private void Add(int first, int last, string? kind)
    {
        if (last > first && (!_found.TryGetValue(first, out var other) || other.EndLine < last)) _found[first] = new(first, last, kind);
    }

    private int LineOf(int position) => _source.Lines.GetLineFromPosition(position).LineNumber;
    private string TextBefore(int position) => _source.ToString(TextSpan.FromBounds(_source.Lines.GetLineFromPosition(position).Start, position));

    [GeneratedRegex(@"\{\s*/\*.*?\*/\s*\}", RegexOptions.Singleline)]
    private static partial Regex Hole();

    [GeneratedRegex(@"^(\s|[)\]};,]|</[\w.]*\s*>)*$")]
    private static partial Regex Closers();
}
