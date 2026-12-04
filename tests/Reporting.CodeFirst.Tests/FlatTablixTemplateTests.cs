using FluentAssertions;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Styling;
using Reporting.Layout.Primitives;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class FlatTablixTemplateTests
{
    private static Report Create(int headerRows, int detailRows, bool repeat, params TablixCell[] cells) =>
        ReportBuilder.Create("Schedule")
            .Page(p => p.CustomPaper("Small", 100, 45).Margins(5))
            .DataSource("Orders", new[] { new { Code = "First" }, new { Code = "Second" } })
            .ReportHeader(h => h.Height(6).Tablix(t => t.DataSet("Orders")
                .RepeatColumnHeaders(repeat).TemplateRows(headerRows, detailRows, cells)).At(0, 0).Size(90, 6))
            .Detail(d => d.Height(0)).Build();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PaginateAsync_MergedBlocks_ClipBordersAndRepeatHeadersAsConfigured(bool repeat)
    {
        var report = await Create(2, 3, repeat,
            new(0, 0, new LabelElement { Text = "Group" }, ColumnSpan: 2, RowSpan: 2),
            new(0, 2, new LabelElement { Text = "Top" }),
            new(1, 2, new LabelElement { Text = "Bottom" }),
            new(2, 0, new TextBoxElement { Expression = "Fields.Code" }, RowSpan: 3),
            new(4, 2, new TextBoxElement { Expression = "Fields.Code" })).PaginateAsync();

        report.Diagnostics.Should().BeEmpty();
        report.Pages.Should().HaveCount(2);
        foreach (var (page, i) in report.Pages.Select((page, i) => (page, i)))
        {
            var text = page.Primitives.OfType<DrawTextPrimitive>().ToArray();
            bool header = i == 0 || repeat;
            text.Count(p => p.Text == "Group").Should().Be(header ? 1 : 0);
            text.Count(p => p.Text == "Bottom").Should().Be(header ? 1 : 0);
            text.Count(p => p.Text == (i == 0 ? "First" : "Second")).Should().Be(2);
            if (header)
            {
                var merged = text.Single(p => p.Text == "Group").Bounds;
                merged.Height.ToMm().Should().BeApproximately(13, 0.03);
                merged.Width.ToMm().Should().BeApproximately(58, 0.04);
                var lines = page.Primitives.OfType<DrawLinePrimitive>();
                lines.Should().NotContain(l => l.From.Y == l.To.Y && l.From.Y > merged.Y &&
                    l.From.Y < merged.Bottom && l.From.X < merged.Right && l.To.X > merged.X);
                lines.Should().NotContain(l => l.From.X == l.To.X && l.From.X > merged.X &&
                    l.From.X < merged.Right && l.From.Y < merged.Bottom && l.To.Y > merged.Y);
            }
        }
    }

    [Fact]
    public async Task PaginateAsync_DetailSpanTallerThanPage_ContinuesWithTheCorrectRecord()
    {
        var report = await Create(2, 8, true,
            new(0, 0, new LabelElement { Text = "Orders" }, RowSpan: 2),
            new(2, 0, new TextBoxElement
            {
                Expression = "Fields.Code",
                Style = Style.Default with { Border = Border.Uniform(BorderLineStyle.Solid, Unit.FromPoint(1), Color.Red) },
            }, RowSpan: 8),
            new(9, 1, new LabelElement { Text = "Done" })).PaginateAsync();

        report.Pages.Should().HaveCount(6);
        var fragments = report.Pages.SelectMany(p => p.Primitives.OfType<DrawTextPrimitive>())
            .Where(t => t.Text is "First" or "Second").ToArray();
        fragments.Select(f => f.Text).Should().Equal("First", "First", "First", "Second", "Second", "Second", "Second");
        var outlines = report.Pages.SelectMany(p => p.Primitives.OfType<DrawRectanglePrimitive>())
            .Where(p => p.Pen?.Color == Color.Red).Select(p => (p.Bounds.Y, p.Bounds.Height));
        outlines.Should().Equal(fragments.Select(f => (f.Bounds.Y, f.Bounds.Height)));
        foreach (var record in fragments.GroupBy(f => f.Text))
        {
            record.Sum(f => f.Bounds.Height.ToMm()).Should().BeApproximately(52, 0.06);
        }
        report.Pages.SelectMany(p => p.Primitives.OfType<DrawTextPrimitive>()).Count(t => t.Text == "Done").Should().Be(2);
        report.Pages.Should().OnlyContain(p => p.Primitives.All(x => x.Bounds.Bottom.ToMm() < 40.04));
    }

    [Fact]
    public async Task PaginateAsync_OversizedHeader_EmitsEveryRowAndTerminates()
    {
        var report = await Create(7, 1, true,
            new(0, 0, new LabelElement { Text = "Header" }, RowSpan: 7),
            new(6, 1, new LabelElement { Text = "Last" }),
            new(7, 0, new TextBoxElement { Expression = "Fields.Code" })).PaginateAsync();

        report.Pages.Should().HaveCount(2);
        report.Pages[1].Primitives.OfType<DrawTextPrimitive>().Select(p => p.Text)
            .Should().Equal("Header", "Last", "First", "Second");
    }

    [Theory]
    [InlineData("No orders", "No orders")]
    [InlineData("=2 + 3", "5")]
    [InlineData(null, null)]
    public async Task PaginateAsync_EmptyCompoundTable_UsesTheMessageOrOnlyTheHeader(string? message, string? expected)
    {
        var report = ReportBuilder.Create("Empty schedule")
            .DataSource("Orders", Array.Empty<string>())
            .ReportHeader(h => h.Height(6).Tablix(t =>
            {
                t.TemplateRows(2, 1,
                    new(0, 0, new LabelElement { Text = "Schedule" }, RowSpan: 2),
                    new(1, 1, new LabelElement { Text = "Time" }),
                    new(2, 0, new LabelElement { Text = "Detail" }));
                if (message is not null)
                {
                    t.NoRowsMessage(message);
                }
            }).At(0, 0).Size(90, 6))
            .Detail(d => d.Height(0)).Build();
        var text = (await report.PaginateAsync()).Pages.Single().Primitives.OfType<DrawTextPrimitive>();
        text.Select(p => p.Text).Should().Equal(expected is null ? ["Schedule", "Time"] : [expected]);
    }

    [Fact]
    public async Task PaginateAsync_HeaderlessDetail_RepeatsOnlyTheRecordBlock()
    {
        var report = await Create(0, 2, true,
            new(0, 0, new TextBoxElement { Expression = "Fields.Code" }, RowSpan: 2),
            new(1, 1, new LabelElement { Text = "End" })).PaginateAsync();
        var cells = report.Pages.Single().Primitives.OfType<DrawTextPrimitive>().ToArray();
        cells.Select(p => p.Text).Should().Equal("First", "End", "Second", "End");
        cells[0].Bounds.Y.ToMm().Should().BeApproximately(5, 0.03);
        cells[2].Bounds.Y.ToMm().Should().BeApproximately(18, 0.03);
    }

    [Theory]
    [InlineData(0, 0, 3)]
    [InlineData(1, 0, 1)]
    public void TemplateRows_InvalidCellRectangle_RejectsDefinition(int row, int col, int span)
    {
        Action build = () => Create(2, 1, true,
            new(0, 0, new LabelElement { Text = "Merged" }, RowSpan: 2),
            new(row, col, new LabelElement { Text = "Invalid" }, RowSpan: span));
        build.Should().Throw<ArgumentException>();
    }
}
