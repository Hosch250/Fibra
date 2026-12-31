using System.ComponentModel.Composition;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Microsoft.VisualStudio.Text.Classification;

namespace Fibra.VisualStudio;

/// <summary>Shows a line of code in the colors of the editor.</summary>
[Export]
[method: ImportingConstructor]
internal sealed class CodeColors(IClassificationFormatMapService formats, IClassificationTypeRegistryService types, IEditorFormatMapService markers)
{
    public TextBlock Show(IEnumerable<CodePart> line)
    {
        // The editor's own colors can be unreadable on the background of a tool window.
        var format = formats.GetClassificationFormatMap("tooltip");
        var highlight = markers.GetEditorFormatMap("text").GetProperties("MarkerFormatDefinition/HighlightedReference")[EditorFormatDefinition.BackgroundBrushId] as Brush;
        var block = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
        foreach (var part in line)
        {
            var run = new Run(part.Text);
            if (types.GetClassificationType(part.Classification) is { } type) run.Foreground = format.GetTextProperties(type).ForegroundBrush;
            if (part.IsReference) run.Background = highlight;
            block.Inlines.Add(run);
        }
        return block;
    }
}
