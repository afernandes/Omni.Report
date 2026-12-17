using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Rendering;

namespace Reporting.Layout.Pagination;

internal sealed partial class BandEmitter
{
    private void EmitTextSlices(IBand band, TextBoxElement box, DrawTextPrimitive block, Unit sliceTop)
    {
        var lines = block.Lines;
        var padding = block.Style.Padding;
        int first = 0;
        while (first < lines.Count)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var offset = first == 0 ? box.Bounds.Y - sliceTop : Unit.Zero;
            var shift = first == 0 ? Unit.Zero : padding.Top - lines[first].Top;
            int end = first;
            Unit height = Unit.Zero;
            while (end < lines.Count)
            {
                var line = lines[end];
                var bottom = line.Top + line.Height + shift + padding.Bottom;
                if (end == lines.Count - 1 && offset + block.Bounds.Height + shift <= page.RemainingInColumn)
                    bottom = block.Bounds.Height + shift;
                if (offset + bottom > page.RemainingInColumn) break;
                height = bottom;
                end++;
            }
            if (end == first)
            {
                if (!page.AtColumnTop)
                {
                    flow.BreakOrAdvance();
                    continue;
                }
                throw new InvalidOperationException($"Text box '{box.Id}' cannot fit line {first + 1} in a full column.");
            }

            int start = lines[first].Start;
            int stop = end == lines.Count ? block.Text.Length : lines[end].Start;
            var partLines = new List<ComposedLine>(end - first);
            for (int i = first; i < end; i++)
            {
                partLines.Add(lines[i].Move(shift, start));
            }
            var local = box.Bounds with { Y = offset, Height = height };
            var part = block with
            {
                Bounds = local with { X = page.Origin.X + local.X, Y = page.Origin.Y + offset },
                Lines = EquatableArray.From(partLines),
                Text = block.Text[start..stop],
                SemanticValue = null
            };
            var element = box with
            {
                Bounds = local,
                Bookmark = first == 0 ? box.Bookmark : null,
                DocumentMapLabel = first == 0 ? box.DocumentMapLabel : null
            };
            var primitives = renderer.RenderContinuation(element, page.Origin, ctx, part);
            var used = offset + height;
            EmitContent(renderer.WithBandBackground(band, page.Origin, page.ColumnWidth, used, ctx, primitives), used);
            first = end;
            if (first < lines.Count) flow.BreakOrAdvance();
        }
    }
}
