using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Rendering;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Serialization;
using Reporting.Styling;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class RichTextSampleTests
{
    [Fact]
    public async Task Build_ReceiptAndRecordedCanvas_PreserveTheSameAmountsAndCustomer()
    {
        using var receipt = await ReopenAsync(Sample32_RichReceipt.Build());
        var expected = string.Join("\n", Text(receipt, 0).Select(t => t.Text));
        Assert.Contains("Maya Chen", expected);
        Assert.Contains("139,90", expected);
        var recorded = Sample32_RichReceipt.Record(new AverageWidthTextMeasurer());
        using var stream = new MemoryStream();
        RenderedReportFile.Save(recorded, stream);
        stream.Position = 0;
        var canvas = RenderedReportFile.Load(stream);
        Assert.Equal(expected, Assert.Single(canvas.Pages[0].Primitives.OfType<DrawTextPrimitive>()).Text);
    }

    [Fact]
    public async Task Build_ContractAcrossPages_PreservesClauseOrderAndReturnTarget()
    {
        using var contract = await ReopenAsync(Sample33_RichContract.Build());
        Assert.True(contract.PageCount > 1);
        Assert.Equal("bm-parties", Assert.Single(contract.Sections).BookmarkId);
        var body = string.Join(" ", Enumerable.Range(0, contract.PageCount)
            .SelectMany(page => Text(contract, page)).Select(t => t.Text));
        Assert.Contains("North Studio engages West Works", body);
        Assert.Matches(@"1\. Scope.*5\. Revisions.*10\. Closeout", body.Replace('\n', ' '));
        Assert.Contains(Text(contract, contract.PageCount - 1).SelectMany(t => t.Navigation),
            n => n.LinkTarget == "#bm-parties");
    }

    [Fact]
    public async Task Build_ReceiptIndex_ResolvesEachStyleAndTargetPerRow()
    {
        using var index = await ReopenAsync(Sample34_RichTablix.Build());
        var cells = Text(index, 0).ToArray();
        var links = cells.SelectMany(t => t.Navigation).Select(n => n.Drillthrough).OfType<ReportDrillthrough>().ToArray();
        Assert.Equal(5, links.Length);
        for (int i = 0; i < links.Length; i++)
        {
            Assert.Equal("Receipt", links[i].ReportName);
            Assert.Equal((1041 + i).ToString(), links[i].Parameters["Id"]?.ToString());
        }
        var payments = cells.Where(c => c.Text.StartsWith("Paid", StringComparison.Ordinal)).ToArray();
        Assert.Equal(5, payments.Length);
        Assert.Contains("Discount applied", payments[0].Text);
        Assert.Equal(Color.FromHex("#047857"), payments[0].Lines[^1].Fragments[0].Style.ForeColor);
        Assert.Contains("Full price", payments[1].Text);
        Assert.Equal(Color.FromHex("#475569"), payments[1].Lines[^1].Fragments[0].Style.ForeColor);
        using var detail = await ReopenAsync(Sample32_RichReceipt.BuildFor(1042));
        Assert.Contains(Text(detail, 0), t => t.Text.Contains("Leo Silva", StringComparison.Ordinal));
    }

    private static IEnumerable<DrawTextPrimitive> Text(PreparedReport document, int page)
        => document.GetPage(page).Primitives.OfType<DrawTextPrimitive>();

    private static Task<PreparedReport> ReopenAsync(Report report)
    {
        var serializer = new OmniPackageSerializer();
        return new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = serializer.LoadFromBytes(serializer.SaveToBytes(report.Definition)),
            DataSources = report.DataSources
        });
    }
}
