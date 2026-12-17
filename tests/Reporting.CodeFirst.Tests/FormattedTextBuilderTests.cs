using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Reporting.Styling;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class FormattedTextBuilderTests
{
    [Fact]
    public async Task Text_InlineBindings_ResolvePerRowAndKeepDistinctNavigation()
    {
        var report = ReportBuilder.Create("Orders")
            .DataSource("Orders", new[] { new { Amount = 5, Url = "https://example.org" }, new { Amount = 30, Url = "javascript:void(0)" } })
            .DetailDataSet("Orders")
            .Detail(d => d.Height(14).Text(t => t
                .Literal("Order", r => r.Bookmark("orders"))
                .Expression("Fields.Amount", r => r.Bind("Style.ForeColor", "IIf(Fields.Amount > 10, 'Red', 'Blue')")
                    .Bind("Style.Font.Size", "Fields.Amount").Bind("Action.Target", "Fields.Url")
                    .Action(ElementAction.ToUrl("https://example.com")))
                .Literal("Back", r => r.Action(ElementAction.ToBookmark("orders")))
                .Literal("Details", r => r.Action(ElementAction.ToDrillthrough("Order",
                    new DrillthroughParameter("Amount", "Fields.Amount")))))
                .At(0, 0).Size(130, 14))
            .Build();

        IReportSerializer[] formats = [new OmniPackageSerializer(), new OmniJsonSerializer(), new RepxSerializer(), new RepJsonSerializer()];
        foreach (var serializer in formats)
        {
            var copy = serializer.LoadFromBytes(serializer.SaveToBytes(report.Definition));
            Assert.Equal(report.Definition, copy);
            using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
            {
                Definition = copy,
                DataSources = report.DataSources
            });
            var blocks = prepared.GetPage(0).Primitives.OfType<DrawTextPrimitive>().ToArray();
            Assert.Equal(2, blocks.Length);
            Assert.Equal("bm-orders", Assert.Single(prepared.Sections).BookmarkId);
            Assert.Equal("https://example.org", blocks[0].Navigation[1].LinkTarget);
            Assert.Null(blocks[1].Navigation[1].LinkTarget);
            Assert.True(blocks[1].Navigation[1].OverridesAction);
            Assert.Equal("#bm-orders", blocks[0].Navigation[2].LinkTarget);
            Assert.Equal("30", blocks[1].Navigation[3].Drillthrough!.Parameters["Amount"]?.ToString());
            Assert.Equal(Color.Blue, blocks[0].Lines[0].Fragments[1].Style.ForeColor);
            Assert.Equal(Color.Red, blocks[1].Lines[0].Fragments[1].Style.ForeColor);
            Assert.Equal(30, blocks[1].Lines[0].Fragments[1].Style.Font.Size);
            Assert.Equal([1, 2, 3, 4], blocks[0].Lines[0].Fragments.Select(f => f.NavigationId).ToArray());
        }
    }

    [Fact]
    public async Task Text_FormattedDefinition_PreservesParagraphsAndPreparedCoordinates()
    {
        var report = ReportBuilder.Create("Orders")
            .DataSource("Orders", new[] { new { Amount = 1250m }, new { Amount = 48m } })
            .DetailDataSet("Orders")
            .Detail(d => d.Height(6).Text(t => t
                .Literal("Amount:").Literal(" ")
                .Expression("Fields.Amount", r => r.Bold().Format("0").Color(Color.Red))
                .Paragraph(p => p.FirstLineIndent(1).SpaceBefore(2).SpaceAfter(1).LineSpacing(0.5)
                    .Align(HorizontalAlignment.Right).ListMarker("•")
                    .Literal("{Fields.Amount}", r => r.Italic().Underline().Bold(false)
                        .BackgroundColor(Color.Blue).Action(ElementAction.ToBookmark("orders")))))
                .At(2, 0).Size(90, 6).ElementCanGrow().ElementCanBreak())
            .Build();
        var expected = await report.PaginateAsync();
        var original = expected.Pages[0].Primitives.OfType<DrawTextPrimitive>().ToArray();
        Assert.Equal(["Amount: 1250\n• {Fields.Amount}", "Amount: 48\n• {Fields.Amount}"],
            original.Select(t => t.Text).ToArray());
        Assert.Equal(Color.Red, original[0].Lines[0].Fragments[1].Style.ForeColor);
        Assert.Equal(2.Mm(), original[0].Bounds.X - expected.Pages[0].PageSetup.Margins.Left);

        IReportSerializer[] formats = [new OmniPackageSerializer(), new OmniJsonSerializer(),
            new RepxSerializer(), new RepJsonSerializer()];
        foreach (var format in formats)
        {
            var copy = format.LoadFromBytes(format.SaveToBytes(report.Definition));
            Assert.Equal(report.Definition, copy);
            using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
            {
                Definition = copy,
                DataSources = report.DataSources
            });
            var cached = prepared.GetPage(0).Primitives.OfType<DrawTextPrimitive>().ToArray();
            Assert.Equal(original.Length, cached.Length);
            for (int i = 0; i < original.Length; i++)
            {
                Assert.Equal(original[i].Text, cached[i].Text);
                Assert.Equal(original[i].Bounds, cached[i].Bounds);
                Assert.Equal(original[i].Lines, cached[i].Lines);
            }
        }
    }

    [Fact]
    public void Build_ReusedCellBuilder_ReturnsIndependentSnapshots()
    {
        var builder = new FormattedTextBuilder().Template("Order {Fields.Number}");
        var first = builder.Build();
        var second = builder.Literal("!").Build();
        Assert.Single(first.Paragraphs[0].Runs);
        Assert.Equal(2, second.Paragraphs[0].Runs.Count);
        Assert.Throws<InvalidOperationException>(() => new FormattedTextBuilder().Build());
        Assert.Throws<ArgumentException>(() => builder.Expression(" "));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Paragraph(p => p.SpaceBefore(-2)));
    }
}
