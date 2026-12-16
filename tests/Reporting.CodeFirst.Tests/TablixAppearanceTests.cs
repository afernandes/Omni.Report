using FluentAssertions;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Styling;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class TablixAppearanceTests
{
    private static Report Build(Action<TablixBuilder> configure) =>
        ReportBuilder.Create("Appearance")
            .DataSource("Items", new[] { new { Name = "A", Amount = 10 }, new { Name = "B", Amount = 20 } })
            .ReportHeader(h => h.Height(8).Tablix(t =>
            {
                t.DataSet("Items").Column("Name", "Fields.Name").Column("Amount", "Fields.Amount");
                configure(t);
            }).At(0, 0).Size(100, 8))
            .Detail(d => d.Height(0)).Build();

    [Fact]
    public async Task BindCell_RepeatedRows_ResolvesStylesAndSharedEdgesOncePerRecord()
    {
        var left = new BorderSide(BorderLineStyle.Solid, Unit.FromMm(1), Color.Red);
        var right = new BorderSide(BorderLineStyle.Dashed, Unit.FromMm(2), Color.Blue);
        var report = await Build(t => t
            .StyleCell(1, 0, new Style(Border: Border.None with { Right = left }))
            .StyleCell(1, 1, new Style(Border: Border.None with { Left = right },
                Padding: Thickness.Uniform(Unit.FromMm(2)),
                HorizontalAlignment: HorizontalAlignment.Right, VerticalAlignment: VerticalAlignment.Bottom))
            .BindCell(1, 1, "Style.Border.Left.Thickness", "IIf(Fields.Amount = 10, 2, 1)")
            .BindCell(1, 1, "Style.BackgroundColor", "IIf(Fields.Amount = 10, '#FF0000', '#0000FF')"))
            .PaginateAsync();

        var primitives = report.Pages.Single().Primitives;
        var values = primitives.OfType<DrawTextPrimitive>().Where(t => t.Text is "10" or "20").ToArray();
        values.Select(t => t.TableCell!.Background).Should().Equal(Color.Red, Color.Blue);
        values.Select(t => t.TableCell!.Border.Left.Color).Should().Equal(Color.Blue, Color.Red);
        foreach (var value in values)
        {
            var box = value.TableCell!.Bounds;
            (value.Bounds.X - box.X).ToMm().Should().BeApproximately(2, 0.03);
            (box.Height - value.Bounds.Height).ToMm().Should().BeApproximately(4, 0.03);
            value.Style.HorizontalAlignment.Should().Be(HorizontalAlignment.Right);
            value.Style.VerticalAlignment.Should().Be(VerticalAlignment.Bottom);
            primitives.OfType<DrawLinePrimitive>().Should().ContainSingle(l =>
                l.From.X == box.X && l.To.X == box.X && l.From.Y == box.Y);
        }
    }

    [Fact]
    public async Task StyleCell_ExplicitNoneAndZeroWidth_SuppressTheFallbackGrid()
    {
        var none = new Style(Border: Border.None);
        var zero = new Style(Border: Border.Uniform(BorderLineStyle.Solid, Unit.Zero, Color.Red));
        var report = await Build(t => t.StyleCell(0, 0, none).StyleCell(0, 1, zero)
            .StyleCell(1, 0, zero).StyleCell(1, 1, none)).PaginateAsync();
        report.Pages.Single().Primitives.OfType<DrawLinePrimitive>().Should().BeEmpty();
    }

    [Fact]
    public void BindCell_InvalidStyleOrMissingAnchor_RejectsTheDefinition()
    {
        Assert.Throws<ArgumentException>(() => Build(t => t.BindCell(1, 0, "Style.Unknown", "1")));
        Assert.Throws<InvalidOperationException>(() => Build(t => t.StyleCell(4, 0, Style.Default)));
    }

    [Fact]
    public async Task BindCell_MatrixMeasure_EvaluatesEachAggregateAndPreservesTheCorner()
    {
        var report = ReportBuilder.Create("Sales")
            .DataSource("Items", new[]
            {
                new { Store = "A", Month = "Jan", Amount = 5 },
                new { Store = "A", Month = "Jan", Amount = 10 },
                new { Store = "B", Month = "Jan", Amount = 3 }
            })
            .ReportHeader(h => h.Height(8).Tablix(t => t.DataSet("Items")
                .RowGroup("Fields.Store").ColumnGroup("Fields.Month").Corner("Store")
                .Measure("Amount", "Fields.Amount")
                .StyleCell(0, 0, new Style(ForeColor: Color.Blue))
                .BindCell(1, 1, "Style.ForeColor", "IIf(Value > 10, '#FF0000', '#0000FF')"))
                .At(0, 0).Size(100, 8))
            .Detail(d => d.Height(0)).Build();
        var result = await report.PaginateAsync();
        var texts = result.Pages.Single().Primitives.OfType<DrawTextPrimitive>().ToList();
        texts.Single(c => c.Text == "Store").Style.ForeColor.Should().Be(Color.Blue);
        texts.Single(c => Equals(c.SemanticValue, 15m)).Style.ForeColor.Should().Be(Color.Red);
        texts.Single(c => Equals(c.SemanticValue, 3m)).Style.ForeColor.Should().Be(Color.Blue);
    }
}
