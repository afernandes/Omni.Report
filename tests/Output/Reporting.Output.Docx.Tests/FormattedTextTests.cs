using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using Reporting.CodeFirst;
using Reporting.Elements;
using Xunit;

namespace Reporting.Output.Docx.Tests;

public sealed class FormattedTextTests
{
    [Fact]
    public async Task Export_AdjacentRuns_PreservesEditableStylesAndLinks()
    {
        var report = await ReportBuilder.Create("Invoice")
            .Detail(d => d.Height(24).Text(t => t
                .Literal("North", r => r.Bold().Color(Styling.Color.Red).Bookmark("top"))
                .Literal("wind", r => r.Italic().Underline().BackgroundColor(Styling.Color.Blue)
                    .Action(ElementAction.ToUrl("https://example.org/orders")))
                .Literal("\nReturn", r => r.Action(ElementAction.ToBookmark("top"))))
                .At(0, 0).Size(100, 24))
            .Build().PaginateAsync();

        using var stream = new MemoryStream(new DocxExporter().ExportToBytes(report));
        using var file = WordprocessingDocument.Open(stream, false);
        Assert.Empty(new OpenXmlValidator(FileFormatVersions.Office2019).Validate(file));
        var main = file.MainDocumentPart!;
        var cell = Assert.Single(main.Document!.Descendants<TableCell>());
        Assert.Equal("NorthwindReturn", cell.InnerText);
        Assert.Single(cell.Descendants<Break>());
        Assert.Single(cell.Descendants<Bold>());
        Assert.Equal("FF0000", cell.Descendants<Color>().First().Val!.Value);
        var links = cell.Descendants<Hyperlink>().ToArray();
        Assert.Equal("wind", links[0].InnerText);
        Assert.Single(links[0].Descendants<Italic>());
        Assert.Single(links[0].Descendants<Underline>());
        Assert.Equal("0000FF", Assert.Single(links[0].Descendants<Shading>()).Fill!.Value);
        Assert.Equal("https://example.org/orders", Assert.Single(main.HyperlinkRelationships).Uri.AbsoluteUri);
        Assert.Equal(Assert.Single(cell.Descendants<BookmarkStart>()).Name!.Value, links[1].Anchor!.Value);
    }
}
