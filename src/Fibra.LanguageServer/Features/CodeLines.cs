using Fibra.LanguageServer.Protocol;
using Fibra.LanguageServer.Workspaces;
using Microsoft.CodeAnalysis.Classification;
using Microsoft.CodeAnalysis.Text;

namespace Fibra.LanguageServer.Features;

/// <summary>Lines of a file with their colors, for a list of references.</summary>
internal sealed class CodeLines(SourceText text, IReadOnlyList<(string Classification, TextSpan Span)> classified)
{
    public static async Task<CodeLines> OfAsync(Snapshot snapshot, string path, SourceText text, CancellationToken cancel)
    {
        if (snapshot.Files.TryGetValue(path, out var file)) return new(text, await Coloring.ClassifyAsync(snapshot, file, cancel));
        // CSS files stay without colors.
        if (snapshot.DocumentAt(path) is not { } document) return new(text, []);
        return new(text, [.. (await Classifier.GetClassifiedSpansAsync(document, new(0, text.Length), cancel)).Select(c => (c.ClassificationType, c.TextSpan))]);
    }

    /// <summary>The line that has the start of the name, without its indentation.</summary>
    public List<CodePart> At(TextSpan name)
    {
        var line = text.Lines.GetLineFromPosition(name.Start).Span;
        while (line.Start < name.Start && char.IsWhiteSpace(text[line.Start])) line = TextSpan.FromBounds(line.Start + 1, line.End);

        var classifications = new string[line.Length];
        Array.Fill(classifications, ClassificationTypeNames.Text);
        // Of a prop's copies, the last is the parameter that the body sees.
        foreach (var (classification, span) in classified)
            // Those only add to another, as "static symbol" does.
            if (line.Intersection(span) is { } part && !ClassificationTypeNames.AdditiveTypeNames.Contains(classification))
                Array.Fill(classifications, classification, part.Start - line.Start, part.Length);

        var parts = new List<CodePart>();
        for (int start = 0, end = 1; end <= line.Length; end++)
        {
            if (end < line.Length && KindAt(end) == KindAt(start)) continue;
            parts.Add(new(text.ToString(new(line.Start + start, end - start)), classifications[start], name.Contains(line.Start + start)));
            start = end;
        }
        return parts;

        (string, bool) KindAt(int index) => (classifications[index], name.Contains(line.Start + index));
    }
}
