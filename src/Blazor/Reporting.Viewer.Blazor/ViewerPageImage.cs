using Reporting.Layout.Primitives;

namespace Reporting.Viewer.Blazor;

internal sealed record ViewerPageImage(
    byte[]? Png,
    string? SvgMarkup,
    int DisplayWidth,
    double AspectRatio,
    DrawTextPrimitive[] DetailCells,
    IReadOnlyDictionary<int, DrawTextPrimitive> FormattedBlocks)
{
    // Character counts only. The browser copies visible SVG text, never hidden report values.
    internal string? CopyLayout { get; } = SvgMarkup is null || FormattedBlocks.Count == 0 ? null :
        System.Text.Json.JsonSerializer.Serialize(FormattedBlocks.Values.Select(block => new
        {
            lengths = block.Lines.SelectMany(line => line.Fragments).Select(part => part.Length),
            breaks = block.Lines.Where(line => line.Length > 0 && block.Text[line.Start + line.Length - 1] == '\n')
                .Select(line => line.Start + line.Length - 1)
        }));
}
