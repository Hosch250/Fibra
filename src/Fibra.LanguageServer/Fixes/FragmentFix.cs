using Fibra.CodeFixes;
using Fibra.LanguageServer.Formatting;
using Fibra.LanguageServer.Workspaces;
using Microsoft.CodeAnalysis.Text;

namespace Fibra.LanguageServer.Fixes;

/// <summary>Puts elements that follow each other in a fragment.</summary>
internal static class FragmentFix
{
    /// <param name="error">From the second element's start to the end of its name.</param>
    public static TextFix? Find(CsxFile file, TextSpan error)
    {
        var elements = file.Elements.ToList();
        if (elements.Find(e => e.NameSpan.End == error.End) is not { Previous: { } first } last) return null;
        while (elements.Find(e => ReferenceEquals(e.Previous, last)) is { } next) last = next;

        // A C# comment between them would become text.
        for (var element = last; element.Previous is { } previous; element = previous)
            if (!string.IsNullOrWhiteSpace(file.Text.ToString(TextSpan.FromBounds(previous.Span.End, element.Span.Start)))) return null;
        return new("Put them in a fragment", Wrap(file.Text, TextSpan.FromBounds(first.Span.Start, last.Span.End)));
    }

    private static TextChange[] Wrap(SourceText text, TextSpan content)
    {
        var (first, last) = (text.Lines.GetLineFromPosition(content.Start), text.Lines.GetLineFromPosition(content.End));
        var indent = text.ToString(TextSpan.FromBounds(first.Start, content.Start));
        var code = text.ToString(content);
        // More indentation would change what's in a string of several lines.
        if (first == last || !string.IsNullOrWhiteSpace(indent) || code.Contains("\"\"\"") || code.Contains("@\""))
            return [new(new(content.Start, 0), "<>"), new(new(content.End, 0), "</>")];

        var newLine = text.ToString(TextSpan.FromBounds(first.End, first.EndIncludingLineBreak));
        var unit = FileIndentation.SizeOf(text.Lines.Select(line => line.ToString())) is { } size ? new string(' ', size) : "\t";
        var lines = text.Lines.Skip(first.LineNumber + 1).Take(last.LineNumber - first.LineNumber).Where(line => line.Span.Length > 0);
        return [
            new(new(content.Start, 0), $"<>{newLine}{indent}{unit}"),
            .. lines.Select(line => new TextChange(new(line.Start, 0), unit)),
            new(new(content.End, 0), $"{newLine}{indent}</>"),
        ];
    }
}
