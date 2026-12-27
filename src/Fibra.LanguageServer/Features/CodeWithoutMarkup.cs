using Fibra.Compiler;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Fibra.LanguageServer.Features;

/// <summary>
/// The C# as it's written, with a number in the place of each element. It keeps every position, unlike the lowered code,
/// so what is found in it needs no mapping.
/// </summary>
internal static class CodeWithoutMarkup
{
    public static string Of(SourceText source, CodeSyntax code)
    {
        if (code.Parts.Count == 0) return "";
        var start = code.Parts[0].Span.Start;
        var text = source.ToString(TextSpan.FromBounds(start, code.Parts[^1].Span.End)).ToCharArray();
        foreach (var element in code.Parts.OfType<MarkupElement>())
            Replace(text.AsSpan(element.Span.Start - start, element.Span.Length));
        return new(text);
    }

    /// <summary>The number is at the end, because "return&lt;p/&gt;" needs a space.</summary>
    private static void Replace(Span<char> element)
    {
        var last = 0;
        for (var i = 0; i < element.Length; i++)
        {
            if (SyntaxFacts.IsNewLine(element[i])) continue;
            element[i] = ' ';
            last = i;
        }
        element[last] = '0';
    }
}
