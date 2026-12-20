using Reporting.Tests;
using Reporting.Bands;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Styling;
using Xunit;

namespace Reporting.Layout.Tests;

public sealed class FormattedTextTests
{
    private static Task<RenderedReport> Render(TextBoxElement box)
    {
        var definition = new ReportDefinition("Payments", PageSetup.A4Portrait,
            new DetailBand(2.Mm(), new([box])) { CanShrink = true });
        return new ReportPaginator().PaginateAsync(TestData.BuildRequest(definition,
            [new Venda("Central", "Notebook", 1250m)]));
    }

    private static TextBoxElement Box(params TextRun[] runs) => new()
    {
        Id = "receipt",
        Expression = "ignored",
        Bounds = new Rectangle(0.Mm(), 0.Mm(), 100.Mm(), 2.Mm()),
        TextRuns = new(runs),
        CanGrow = true
    };

    [Fact]
    public async Task PaginateAsync_NamedRunRetainsParentFont_BeforeAndAfterRemoval()
    {
        var box = Box(new TextRun("Total", new Style(BasedOn: "Accent"))) with
        {
            Style = new Style(Font: new Font("Inter", 17))
        };
        var editor = new ReportStyleEditor(new ReportDefinition("Payments", PageSetup.A4Portrait,
            new DetailBand(12.Mm(), new([box]))))
            .Set("Accent", new Style(ForeColor: Color.Red).WithFontStyle(FontStyle.Bold));

        foreach (var definition in new[] { editor.Definition, editor.Remove("Accent").Definition })
        {
            var report = await new ReportPaginator().PaginateAsync(TestData.BuildRequest(definition,
                [new Venda("Central", "Notebook", 1250m)]));
            var text = Assert.Single(report.Pages[0].Primitives.OfType<DrawTextPrimitive>());
            var fragment = Assert.Single(Assert.Single(text.Lines).Fragments);
            Assert.Equal(Color.Red, fragment.Style.ForeColor);
            Assert.Equal(new Font("Inter", 17, FontStyle.Bold), fragment.Style.Font);
        }
    }

    [Fact]
    public async Task PaginateAsync_MixedStyles_RetainsLogicalSearchAndAlignedBaselinesAfterReload()
    {
        var box = Box(new TextRun("Paid by ") { Kind = TextRunKind.Literal },
            new TextRun("Fields.Cliente", new Style(Font: new Font("Arial", 18), ForeColor: Color.Red))
            { Kind = TextRunKind.Expression, AddStyle = FontStyle.Bold },
            new TextRun(" {Fields.Total:0}"));
        var report = await Render(box);
        using var stream = new MemoryStream();
        RenderedReportFile.Save(report, stream);
        stream.Position = 0;
        var copy = RenderedReportFile.Load(stream);
        var text = Assert.Single(copy.Pages[0].Primitives.OfType<DrawTextPrimitive>());
        Assert.Equal("Paid by Central 1250", text.Text);
        Assert.Null(text.SemanticValue);
        Assert.Single(new ReportTextSearch("by Central").Find(copy).SelectMany(batch => batch.Matches));
        var line = Assert.Single(text.Lines);
        Assert.Equal(3, line.Fragments.Count);
        Assert.Equal(FontStyle.Bold, line.Fragments[1].Style.Font.Style);
        Assert.Equal(Color.Red, line.Fragments[1].Style.ForeColor);
        Assert.Single(line.Fragments.Select(f => f.Bounds.Y + Unit.FromPoint(f.Style.Font.Size)).Distinct());
        Assert.Equal(text.Bounds.Height, line.Height);
        Assert.True(text.Bounds.Height > box.Bounds.Height);
    }

    [Fact]
    public async Task PaginateAsync_Paragraphs_UsesSpacingIndentMarkersAndLiteralBraces()
    {
        var box = Box() with
        {
            Paragraphs = new([
                new TextParagraph(new([new TextRun("{Fields.Total}") { Kind = TextRunKind.Literal }]),
                    FirstLineIndent: 4.Mm(), SpaceAfter: 2.Mm(), ListMarker: "1."),
                new TextParagraph(new([new TextRun("Second\nThird") { Kind = TextRunKind.Literal }]),
                    HorizontalAlignment.Right, SpaceBefore: 1.Mm(), LineSpacing: 2.Mm())
            ])
        };
        var text = Assert.Single((await Render(box)).Pages[0].Primitives.OfType<DrawTextPrimitive>());
        Assert.Equal("1. {Fields.Total}\nSecond\nThird", text.Text);
        Assert.Equal(3, text.Lines.Count);
        Assert.Equal(4.Mm(), text.Lines[0].Fragments[0].Bounds.X);
        Assert.Equal(text.Lines[0].Height + 2.Mm() + 1.Mm(), text.Lines[1].Top);
        Assert.True(text.Lines[1].Fragments[0].Bounds.X > 50.Mm());
        Assert.Equal(text.Lines[1].Top + text.Lines[1].Height + 2.Mm(), text.Lines[2].Top);
    }

    [Fact]
    public async Task PaginateAsync_BreakableText_PreservesAllRowsAcrossPages()
    {
        string rows = string.Join("\n", Enumerable.Range(1, 120).Select(i => $"Row{i:000}"));
        var box = Box(new TextRun(rows, Action: ElementAction.ToBookmark("start"))
        {
            Kind = TextRunKind.Literal,
            Bookmark = "start"
        }) with
        {
            CanBreak = true,
            Style = new Style(Font: new Font("Arial", 16), BackgroundColor: Color.Red)
        };
        var report = await Render(box);
        Assert.True(report.PageCount >= 3);
        var parts = report.Pages.Select(p => Assert.Single(p.Primitives.OfType<DrawTextPrimitive>())).ToArray();
        Assert.Equal(rows, string.Concat(parts.Select(t => t.Text)));
        Assert.Equal(120, parts.Sum(t => t.Lines.Count));
        foreach (var part in parts)
        {
            Assert.Equal(0, part.Lines[0].Start);
            Assert.True(part.Bounds.Height <= PageSetup.A4Portrait.ContentHeight);
            Assert.All(part.Lines, line => Assert.True(line.Top + line.Height <= part.Bounds.Height));
        }
        using var stream = new MemoryStream();
        RenderedReportFile.Save(report, stream);
        stream.Position = 0;
        var reopened = RenderedReportFile.Load(stream);
        Assert.Equal(report.PageCount, reopened.PageCount);
        Assert.Equal(0, Assert.Single(reopened.GetSections()).PageIndex);
        foreach (var page in reopened.Pages)
        {
            var block = Assert.Single(page.Primitives.OfType<DrawTextPrimitive>());
            Assert.Equal("#bm-start", Assert.Single(block.Navigation).LinkTarget);
            Assert.All(block.Lines.SelectMany(line => line.Fragments), part => Assert.Equal(1, part.NavigationId));
        }
    }

    [Fact]
    public async Task PaginateAsync_FixedAndShrinkableBoxes_HonorHeightPolicy()
    {
        var box = Box(new TextRun("Fields.Total", new Style(Format: "0"))) with
        {
            Bounds = new Rectangle(0.Mm(), 0.Mm(), 80.Mm(), 30.Mm()),
            CanGrow = false
        };
        var fixedText = Assert.Single((await Render(box)).Pages[0].Primitives.OfType<DrawTextPrimitive>());
        var shorter = Assert.Single((await Render(box with { CanShrink = true })).Pages[0].Primitives.OfType<DrawTextPrimitive>());
        Assert.Equal(30.Mm(), fixedText.Bounds.Height);
        Assert.True(shorter.Bounds.Height < fixedText.Bounds.Height);
    }

    [Fact]
    public void Compose_WordSpanningStylesAndCombiningMarks_WrapsWithoutSplittingGraphemes()
    {
        var composer = new TextComposer(new AverageWidthTextMeasurer());
        var basis = TextStyle.Default;
        var result = composer.Compose([new ResolvedParagraph(
            [new InlineText("ABC DE", basis), new InlineText("FG", basis.WithColor(Color.Red))],
            HorizontalAlignment.Left)], Unit.FromPoint(30), basis);
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal(4, result.Lines[1].Start);
        var narrow = composer.Compose([new ResolvedParagraph(
            [new InlineText("e\u0301😀", basis)], HorizontalAlignment.Left)], new Unit(1), basis);
        Assert.Equal(2, narrow.Lines.Count);
        Assert.Equal(2, narrow.Lines[0].Length);
        Assert.Equal(2, narrow.Lines[1].Length);
    }

    [Fact]
    public async Task Save_FormattedDocument_RejectsCorruptRangesAndDowngradedVersion()
    {
        var report = await Render(Box(new TextRun("Paid") { Kind = TextRunKind.Literal }));
        using var stream = new MemoryStream();
        RenderedReportFile.Save(report, stream);
        using var downgraded = PackageMutation.Rewrite(stream, entries => entries["manifest.json"]["version"] = 2);
        Assert.Throws<InvalidDataException>(() => RenderedReportFile.Load(downgraded));
        foreach (var length in new[] { 2, int.MaxValue })
        {
            using var invalid = PackageMutation.Rewrite(stream, entries =>
                entries["pages/000000.json"]["primitives"]![0]!["lines"]![0]!["fragments"]![0]!["length"] = length);
            Assert.Throws<InvalidDataException>(() => RenderedReportFile.Load(invalid));
        }
    }

    [Fact]
    public async Task PaginateAsync_InheritedBold_CanBeRemovedFromOneSpan()
    {
        var box = Box(new TextRun("A") { Kind = TextRunKind.Literal },
            new TextRun("B") { Kind = TextRunKind.Literal, RemoveStyle = FontStyle.Bold }) with
        {
            Style = new Style(Font: new Font("Arial", 11, FontStyle.Bold))
        };
        var block = Assert.Single((await Render(box)).Pages[0].Primitives.OfType<DrawTextPrimitive>());
        var fragments = Assert.Single(block.Lines).Fragments;
        Assert.Equal(FontStyle.Bold, fragments[0].Style.Font.Style);
        Assert.Equal(FontStyle.Regular, fragments[1].Style.Font.Style);
    }

    [Fact]
    public async Task PaginateAsync_UnbreakableOversizedBox_IdentifiesTheElement()
    {
        var box = Box(new TextRun(new string('\n', 130)) { Kind = TextRunKind.Literal });
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Render(box));
        Assert.Contains(box.Id, error.Message);
    }
}
