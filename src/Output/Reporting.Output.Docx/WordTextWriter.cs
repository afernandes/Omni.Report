using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Reporting.Layout.Primitives;
using Reporting.Layout.Tabular;
using Reporting.Rendering;
using FontStyle = Reporting.Styling.FontStyle;

namespace Reporting.Output.Docx;

internal sealed class WordTextWriter
{
    private readonly MainDocumentPart _main;
    private readonly Dictionary<string, string> _anchors = new(StringComparer.Ordinal);
    private readonly HashSet<string> _written = new(StringComparer.Ordinal);
    private readonly Dictionary<Uri, string> _links = [];

    internal WordTextWriter(MainDocumentPart main, LayoutPrimitiveGrid grid)
    {
        _main = main;
        foreach (var text in grid.Rows.SelectMany(row => row.Sources.Values))
        {
            Register(text.BookmarkId);
            foreach (var entry in text.Navigation) Register(entry.BookmarkId);
        }
    }

    private void Register(string? id)
    {
        if (id is not null) _anchors.TryAdd(id, _anchors.Count.ToString(CultureInfo.InvariantCulture));
    }

    internal void Apply(TableCell cell, DrawTextPrimitive text)
    {
        var paragraph = cell.GetFirstChild<Paragraph>()!;
        if (text.Lines.Count > 0)
        {
            paragraph.RemoveAllChildren<Run>();
            foreach (var line in text.Lines)
            {
                foreach (var part in line.Fragments)
                {
                    var target = text.ResolveNavigation(part);
                    var run = new Run(Properties(part), new Text(text.Text.Substring(part.Start, part.Length))
                    {
                        Space = SpaceProcessingModeValues.Preserve
                    });
                    var content = Wrap(run, target.LinkTarget);
                    paragraph.AppendChild(content);
                    Mark(content, target.BookmarkId);
                }
                if (line.Length > 0 && text.Text[line.Start + line.Length - 1] == '\n')
                {
                    paragraph.AppendChild(new Run(new Break()));
                }
            }
        }
        if (paragraph.FirstChild is not null && text.BookmarkId is { } id &&
            _anchors.TryGetValue(id, out var key) && _written.Add(id))
        {
            var start = new BookmarkStart { Id = key, Name = "Report" + key };
            paragraph.InsertAfter(start, paragraph.ParagraphProperties);
            paragraph.AppendChild(new BookmarkEnd { Id = key });
        }
    }

    private void Mark(OpenXmlElement content, string? id)
    {
        if (id is null || !_anchors.TryGetValue(id, out var key) || !_written.Add(id)) return;
        content.InsertBeforeSelf(new BookmarkStart { Id = key, Name = "Report" + key });
        content.InsertAfterSelf(new BookmarkEnd { Id = key });
    }

    private OpenXmlElement Wrap(Run run, string? link)
    {
        if (link is null) return run;
        if (link.StartsWith('#'))
        {
            return _anchors.TryGetValue(link[1..], out var key) ? new Hyperlink(run) { Anchor = "Report" + key } : run;
        }
        if (!Uri.TryCreate(link, UriKind.Absolute, out var url) || url.IsFile) return run;
        if (!_links.TryGetValue(url, out var id))
        {
            id = _main.AddHyperlinkRelationship(url, true).Id;
            _links.Add(url, id);
        }
        return new Hyperlink(run) { Id = id };
    }

    private static RunProperties Properties(TextFragment part)
    {
        var font = part.Style.Font;
        var props = new RunProperties(new RunFonts { Ascii = font.Family, HighAnsi = font.Family, EastAsia = font.Family });
        if (font.Style.HasFlag(FontStyle.Bold)) props.AppendChild(new Bold());
        if (font.Style.HasFlag(FontStyle.Italic)) props.AppendChild(new Italic());
        if (font.Style.HasFlag(FontStyle.Strikeout)) props.AppendChild(new Strike());
        props.AppendChild(new Color { Val = Rgb(part.Style.ForeColor) });
        props.AppendChild(new FontSize { Val = Math.Clamp(Math.Round(font.Size * 2), 2, 1638).ToString(CultureInfo.InvariantCulture) });
        if (font.Style.HasFlag(FontStyle.Underline)) props.AppendChild(new Underline { Val = UnderlineValues.Single });
        if (part.BackgroundColor is { A: > 0 } fill)
        {
            props.AppendChild(new Shading { Val = ShadingPatternValues.Clear, Fill = Rgb(fill) });
        }
        return props;
    }

    private static string Rgb(Reporting.Styling.Color color) => $"{color.R:X2}{color.G:X2}{color.B:X2}";
}
