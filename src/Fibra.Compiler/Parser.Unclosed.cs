namespace Fibra.Compiler;

/// <summary>
/// Remembers elements that are never closed. Each of them reads to the end of the file and then goes back to where it
/// recovers, so whatever follows is read again. Without this, the time doubles with each such element.
/// </summary>
public sealed partial class Parser
{
    /// <param name="Names">The close tags that the element looked up, and whether an element around it has that name.</param>
    private sealed record UnclosedElement(MarkupElement Element, IReadOnlyList<CsxDiagnostic> Diagnostics, IReadOnlyList<(string Name, bool IsOpen)> Names);

    /// <summary>By where they start.</summary>
    private readonly Dictionary<int, UnclosedElement> _unclosed = [];
    /// <summary>The names of close tags that didn't match the innermost element, in the order they were read.</summary>
    private readonly List<string> _lookedUp = [];

    /// <summary>Null when it wasn't read yet, or could end elsewhere because the elements around it are others now.</summary>
    private MarkupElement? TakeUnclosed()
    {
        if (!_unclosed.TryGetValue(_position, out var known) || known.Names.Any(n => _openElements.Contains(n.Name) != n.IsOpen)) return null;
        _diagnostics.AddRange(known.Diagnostics);
        _lookedUp.AddRange(known.Names.Select(n => n.Name));
        _position = known.Element.Span.End;
        return known.Element;
    }

    /// <summary>Call it when the element is no longer in the open elements.</summary>
    private void RememberUnclosed(MarkupElement element, int firstDiagnostic, int firstLookup) =>
        _unclosed[element.Span.Start] = new(element, [.. _diagnostics.Skip(firstDiagnostic)],
            [.. _lookedUp.Skip(firstLookup).Distinct().Select(name => (name, _openElements.Contains(name)))]);
}
