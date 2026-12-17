using System.Text;
using Reporting.Common;
using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Rendering;

/// <summary>Composes resolved paragraphs in physical units. Wrapping is independent of style boundaries.</summary>
public sealed class TextComposer(ITextMeasurer measurer)
{
    /// <summary>Returns a logical string with stable offsets and lines relative to the top of the box.</summary>
    public ComposedText Compose(IEnumerable<ResolvedParagraph> paragraphs, Unit width, TextStyle basis)
    {
        var text = new StringBuilder();
        var lines = new List<ComposedLine>();
        var padding = basis.Padding;
        var top = padding.Top;
        foreach (var paragraph in paragraphs)
        {
            if (lines.Count > 0)
            {
                text.Append('\n');
                lines[^1] = lines[^1] with { Length = lines[^1].Length + 1 };
            }
            top += paragraph.SpaceBefore;
            var writer = new ParagraphComposer(measurer, basis, width, paragraph, text, lines, top);
            top = writer.Compose() + paragraph.SpaceAfter;
        }
        return new ComposedText(text.ToString(), top + padding.Bottom, EquatableArray.From(lines));
    }
}
