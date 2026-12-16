using Reporting.Elements;
using Reporting.Layout.Primitives;
using Reporting.Styling;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class TablixRangeTests
{
    [Fact]
    public async Task CopyRange_StyledExpression_CreatesIndependentCellsAndEvaluatesEachRecord()
    {
        var source = new TextBoxElement { Name = "OrderCode", Expression = "Fields.Code" };
        var report = ReportBuilder.Create("Orders")
            .DataSource("Orders", new[] { new { Code = "First" }, new { Code = "Second" } })
            .Detail(d => d.Height(10).Tablix(t => t.DataSet("Orders")
                .TemplateRows(1, 1,
                    new TablixCell(0, 0, new LabelElement { Text = "Order" }, ColumnSpan: 2),
                    new TablixCell(1, 0, source),
                    new TablixCell(1, 1, new TextBoxElement { Expression = "" }))
                .StyleCell(1, 0, Style.Default with { Format = "N2" })
                .CopyRange(1, 0, 1, 1, 1, 1)).At(0, 0).Size(100, 10))
            .Build();
        var table = Assert.IsType<TablixElement>(Assert.Single(report.Definition.Detail.Elements));
        var copy = Assert.IsType<TextBoxElement>(table.Cells[2].Content);
        Assert.NotEqual(source.Id, copy.Id);
        Assert.Null(copy.Name);
        Assert.Equal("N2", copy.Style.Format);
        Assert.Equal(source.Expression, copy.Expression);
        var pages = await report.PaginateAsync();
        var text = pages.Pages.SelectMany(p => p.Primitives.OfType<DrawTextPrimitive>()).Select(p => p.Text);
        Assert.Equal(["First", "First", "Second", "Second"], text.Where(s => s != "Order"));
    }

    [Fact]
    public void Paste_MergedRange_RejectsPartialOverwriteAndOutOfBoundsWithoutMutatingSource()
    {
        var table = new TablixElement
        {
            Cells = new([
                new TablixCell(0, 0, new LabelElement { Text = "Title" }, ColumnSpan: 2),
                new TablixCell(1, 0, new TextBoxElement { Expression = "" }),
                new TablixCell(1, 1, new TextBoxElement { Expression = "" })
            ])
        };
        Assert.Throws<ArgumentException>(() => FlatTablixRange.Copy(table, 0, 0, 1, 1));
        var single = FlatTablixRange.Copy(table, 1, 0, 1, 1);
        Assert.Throws<ArgumentException>(() => single.Paste(table, 0, 1));
        var range = FlatTablixRange.Copy(table, 0, 0, 1, 2);
        Assert.False(range.CanPaste(table, 1, 1));
        var pasted = range.Paste(table, 1, 0);
        Assert.Equal(2, pasted.Cells.Count);
        Assert.Equal(2, pasted.Cells[1].ColumnSpan);
        Assert.NotEqual(pasted.Cells[0].Content!.Id, pasted.Cells[1].Content!.Id);
        Assert.Equal(3, table.Cells.Count);
    }
}
