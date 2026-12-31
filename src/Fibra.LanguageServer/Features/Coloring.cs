using Fibra.LanguageServer.Protocol;
using Fibra.LanguageServer.Workspaces;
using Microsoft.CodeAnalysis.Classification;
using Microsoft.CodeAnalysis.Text;

namespace Fibra.LanguageServer.Features;

/// <summary>
/// Semantic colors for names. Everything else has the right color already, from the extension's TextMate grammar.
/// </summary>
internal static class Coloring
{
    public static readonly string[] TokenTypes =
        ["namespace", "class", "struct", "interface", "enum", "typeParameter", "parameter", "variable", "property", "enumMember", "event", "method"];

    public static async Task<SemanticTokens> GetAsync(Snapshot snapshot, CsxFile file, CancellationToken cancel)
    {
        var tokens = (await ClassifyAsync(snapshot, file, cancel))
            .Select(c => (Type: TypeOf(c.Classification), c.Span))
            .Where(t => t.Type >= 0)
            // Of a prop's copies, the last is the parameter that the body sees.
            .Reverse().DistinctBy(t => t.Span.Start).OrderBy(t => t.Span.Start);
        return new(Encode(file.Text, tokens));
    }

    /// <summary>Roslyn's classifications of the C# in a file, and of the names of components.</summary>
    public static async Task<List<(string Classification, TextSpan Span)>> ClassifyAsync(Snapshot snapshot, CsxFile file, CancellationToken cancel)
    {
        var classified = await Classifier.GetClassifiedSpansAsync(snapshot.DocumentOf(file), new(0, file.Code.Text.Length), cancel);
        // The names of HTML elements and attributes would look like methods and parameters.
        var markup = file.Elements.SelectMany(e => e.Attributes.Select(a => a.NameSpan).Concat(e.IsIntrinsic ? [e.NameSpan] : [])).ToHashSet();
        return [.. classified
            .Select(c => (c.ClassificationType, Span: file.Code.ToCopiedSource(c.TextSpan) ?? default))
            .Where(c => !markup.Contains(c.Span))
            .Concat(file.Elements.Where(e => !e.IsIntrinsic && e.CloseNameSpan is not null).Select(e => (ClassificationTypeNames.ClassName, Span: e.CloseNameSpan!.Value)))
            .Where(c => c.Span.Length > 0)];
    }

    /// <summary>The protocol's format: five numbers per token, with positions relative to the token before.</summary>
    private static List<int> Encode(SourceText text, IEnumerable<(int Type, TextSpan Span)> tokens)
    {
        var data = new List<int>();
        var last = new LinePosition(0, 0);
        foreach (var (type, span) in tokens)
        {
            var start = text.Lines.GetLinePosition(span.Start);
            data.AddRange([start.Line - last.Line, start.Line == last.Line ? start.Character - last.Character : start.Character, span.Length, type, 0]);
            last = start;
        }
        return data;
    }

    private static int TypeOf(string classification) => Array.IndexOf(TokenTypes, classification switch
    {
        ClassificationTypeNames.NamespaceName => "namespace",
        ClassificationTypeNames.ClassName or ClassificationTypeNames.RecordClassName or ClassificationTypeNames.DelegateName => "class",
        ClassificationTypeNames.StructName or ClassificationTypeNames.RecordStructName => "struct",
        ClassificationTypeNames.InterfaceName => "interface",
        ClassificationTypeNames.EnumName => "enum",
        ClassificationTypeNames.TypeParameterName => "typeParameter",
        ClassificationTypeNames.ParameterName => "parameter",
        ClassificationTypeNames.LocalName or ClassificationTypeNames.FieldName or ClassificationTypeNames.ConstantName => "variable",
        ClassificationTypeNames.PropertyName => "property",
        ClassificationTypeNames.EnumMemberName => "enumMember",
        ClassificationTypeNames.EventName => "event",
        ClassificationTypeNames.MethodName or ClassificationTypeNames.ExtensionMethodName => "method",
        _ => "",
    });
}
