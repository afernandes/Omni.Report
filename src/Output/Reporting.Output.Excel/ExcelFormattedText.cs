using ClosedXML.Excel;
using Reporting.Common;
using Reporting.Layout.Primitives;
using Reporting.Layout.Tabular;
using Reporting.Rendering;
using Reporting.Styling;

namespace Reporting.Output.Excel;

internal static class ExcelFormattedText
{
    internal static void Apply(IXLWorksheet sheet, LayoutPrimitiveGrid grid, ExportWarningHandler? warn, CancellationToken token)
    {
        var fonts = new Dictionary<(Font, Color), IXLFontBase>();
        var anchors = new Dictionary<string, string>(StringComparer.Ordinal);
        var links = new List<(IXLCell Cell, string Target)>();
        int mixedLinks = 0;
        int mixedFills = 0;
        for (int row = 0; row < grid.Rows.Count; row++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var (column, text) in grid.Rows[row].Sources)
            {
                var cell = sheet.Cell(row + 1, column + 1);
                if (text.BookmarkId is { } id) anchors.TryAdd(id, cell.Address.ToStringRelative());
                if (text.Lines.Count == 0 || cell.HasFormula) continue;
                var parts = text.Lines.Count == 1
                    ? text.Lines[0].Fragments
                    : EquatableArray.From(text.Lines.SelectMany(line => line.Fragments));
                if (parts.Count == 0)
                {
                    cell.Value = text.Text;
                    continue;
                }
                if (text.TableCell is null)
                {
                    var sheetRow = sheet.Row(row + 1);
                    var required = text.Lines[^1].Top + text.Lines[^1].Height;
                    sheetRow.Height = Math.Min(409, Math.Max(sheetRow.Height, required.ToPoints() + 2));
                }
                bool mixedFill = false;
                bool mixedLink = false;
                bool hasTarget = false;
                string? target = null;
                foreach (var part in parts)
                {
                    mixedFill |= part.BackgroundColor != parts[0].BackgroundColor;
                    if (text.Navigation.Count == 0 && text.LinkTarget is null) continue;
                    var navigation = text.ResolveNavigation(part);
                    if (navigation.BookmarkId is { } key) anchors.TryAdd(key, cell.Address.ToStringRelative());
                    if (text.Text.AsSpan(part.Start, part.Length).IsWhiteSpace()) continue;
                    mixedLink |= hasTarget && target != navigation.LinkTarget;
                    target = navigation.LinkTarget;
                    hasTarget = true;
                }
                if (mixedLink) mixedLinks++;
                else if (target is not null) links.Add((cell, target));
                if (mixedFill) mixedFills++;
                else if (parts[0].BackgroundColor is { A: > 0 } color) cell.Style.Fill.BackgroundColor = Rgb(color);
                if (text.SemanticValue is null)
                {
                    WriteRuns(cell, text, parts, fonts);
                }
                else
                {
                    var style = parts[0].Style;
                    var font = cell.Style.Font;
                    font.FontName = style.Font.Family;
                    font.FontSize = style.Font.Size;
                    font.Bold = style.Font.Style.HasFlag(FontStyle.Bold);
                    font.Italic = style.Font.Style.HasFlag(FontStyle.Italic);
                    font.Strikethrough = style.Font.Style.HasFlag(FontStyle.Strikeout);
                    font.Underline = style.Font.Style.HasFlag(FontStyle.Underline) ? XLFontUnderlineValues.Single : XLFontUnderlineValues.None;
                    font.FontColor = Rgb(style.ForeColor);
                }
            }
        }
        foreach (var (cell, target) in links)
        {
            if (target.StartsWith('#'))
            {
                if (anchors.TryGetValue(target[1..], out var address)) cell.SetHyperlink(new XLHyperlink(sheet.Cell(address)));
            }
            else if (Uri.TryCreate(target, UriKind.Absolute, out var uri) && !uri.IsFile)
            {
                cell.SetHyperlink(new XLHyperlink(uri));
            }
        }
        if (mixedLinks > 0) warn?.Invoke(new ExportWarning("mixed-cell-links", "Partial or distinct links cannot be represented by one Excel cell.", mixedLinks));
        if (mixedFills > 0) warn?.Invoke(new ExportWarning("mixed-cell-fills", "Excel supports only one background per cell.", mixedFills));
    }

    private static XLColor Rgb(Color color) => XLColor.FromArgb(color.R, color.G, color.B);

    private static void WriteRuns(IXLCell cell, DrawTextPrimitive text,
        EquatableArray<TextFragment> parts, Dictionary<(Font, Color), IXLFontBase> fonts)
    {
        var content = cell.CreateRichText();
        int cursor = 0;
        foreach (var part in parts)
        {
            if (part.Start > cursor) content.AddText(text.Text[cursor..part.Start]);
            var value = text.Text.Substring(part.Start, part.Length);
            var font = part.Style.Font;
            var key = (font, part.Style.ForeColor);
            // ClosedXML copies the font at insertion. Mutating each property afterwards
            // rebuilds the entire cell's immutable rich string for every setter.
            if (fonts.TryGetValue(key, out var cached))
            {
                content.AddText(value, cached);
            }
            else
            {
                var run = content.AddText(value);
                run.FontName = font.Family;
                run.FontSize = font.Size;
                run.Bold = font.Style.HasFlag(FontStyle.Bold);
                run.Italic = font.Style.HasFlag(FontStyle.Italic);
                run.Strikethrough = font.Style.HasFlag(FontStyle.Strikeout);
                run.Underline = font.Style.HasFlag(FontStyle.Underline) ? XLFontUnderlineValues.Single : XLFontUnderlineValues.None;
                run.FontColor = Rgb(part.Style.ForeColor);
                if (fonts.Count < 256) fonts.Add(key, run);
            }
            cursor = part.Start + part.Length;
        }
        if (cursor < text.Text.Length) content.AddText(text.Text[cursor..]);
        cell.Style.Alignment.WrapText = text.Style.WordWrap || text.Text.Contains('\n');
    }
}
