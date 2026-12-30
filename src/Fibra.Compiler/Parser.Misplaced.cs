using Microsoft.CodeAnalysis.Text;

namespace Fibra.Compiler;

/// <summary>Markup where C# would read its "&lt;" as a comparison, which is an error: after a cast or another element (spec 3.1).</summary>
public sealed partial class Parser
{
    /// <summary>Reads the element at the current position. Null, with no errors left behind, when it's a comparison.</summary>
    private MarkupElement? ParseCastMarkup(TextSpan cast)
    {
        var kind = CastTracker.Classify(_source.Substring(cast.Start + 1, cast.Length - 2));
        if (kind == CastKind.None) return null;

        var errorCount = _diagnostics.Count;
        var element = ParseElement();
        // "(count) <limit" is fine, so after a plain name only a complete element counts.
        if (kind == CastKind.Possible && _diagnostics.Skip(errorCount).Any(d => d.Id != DiagnosticIds.CastMarkup))
        {
            _diagnostics.RemoveRange(errorCount, _diagnostics.Count - errorCount);
            return null;
        }

        Report(DiagnosticIds.CastMarkup, $"To cast markup, put it in parentheses: {_source.Substring(cast.Start, cast.Length)}({Outline(element)}).",
            cast.Start, element.NameSpan.End - cast.Start);
        return element;
    }

    /// <summary>Reads the element at the current position, which follows another one. Nothing can be compared with an element.</summary>
    private MarkupElement ParseSecondElement(MarkupElement previous)
    {
        var start = _position;
        var element = ParseElement() with { Previous = previous };
        // One error is enough for all that follow, or when the end of the first one is wrong.
        if (previous.Previous is null && !_diagnostics.Any(d => previous.Span.IntersectsWith(d.Span)))
            Report(DiagnosticIds.SecondElement, "Only one element can be here. Put it and the one before it in a fragment: <>…</>.", start, element.NameSpan.End - start);
        return element;
    }

    private static string Outline(MarkupElement element)
    {
        var attributes = element.Attributes.Count > 0 ? " …" : "";
        return element.CloseNameSpan is null ? $"<{element.Name}{attributes}/>" : $"<{element.Name}{attributes}>…</{element.Name}>";
    }
}
