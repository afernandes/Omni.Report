using System.Globalization;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;
using Xunit;

namespace Reporting.Document.Tests;

public sealed class ReportTextSearchTests
{
    private static RenderedReport Document(params string[] texts)
    {
        var page = new RenderedPage(1, PhysicalPageSetup.A4Portrait,
            new(texts.Select(value => (LayoutPrimitive)new DrawTextPrimitive
            {
                Text = value,
                Style = TextStyle.Default,
                SemanticValue = 12345m
            }).ToArray()));
        return new RenderedReport("Example", new([page]));
    }

    [Fact]
    public void Find_DisplayedValues_MatchesCurrencyAndCanonicalAccentsWithoutReadingRawValues()
    {
        var report = Document("Preço R$ 88,00", "café CAFÉ café2 cafe cafe\u0301");
        var culture = CultureInfo.GetCultureInfo("pt-BR");
        var search = new ReportTextSearch("café", wholeWord: true, culture: culture);
        var hits = search.Find(report).SelectMany(b => b.Matches).ToArray();
        Assert.Equal(new[] { "café", "CAFÉ", "cafe\u0301" }, hits.Select(hit => hit.Found));
        Assert.Equal(5, hits[^1].Length);
        Assert.Equal(2, new ReportTextSearch("café", true, true, culture).Find(report).Single().Matches.Count);
        Assert.Single(new ReportTextSearch("R$ 88,00").Find(report).Single().Matches);
        Assert.Empty(new ReportTextSearch("12345").Find(report).Single().Matches);
        Assert.Empty(new ReportTextSearch("00café").Find(report).Single().Matches);
    }

    [Fact]
    public void Find_NestedClipOnReopenedDocument_SkipsFullyClippedBlocks()
    {
        var outer = new Rectangle(0.Mm(), 0.Mm(), 40.Mm(), 40.Mm());
        var inner = new Rectangle(10.Mm(), 10.Mm(), 5.Mm(), 5.Mm());
        var text = new DrawTextPrimitive
        {
            Text = "Sample",
            Style = TextStyle.Default,
            Bounds = outer,
            ClipBounds = outer,
            AdditionalClips = new([new CanvasClip(inner, Unit.Zero)])
        };
        var hidden = text with { Bounds = new Rectangle(20.Mm(), 20.Mm(), 10.Mm(), 10.Mm()) };
        var page = new RenderedPage(1, PhysicalPageSetup.A4Portrait, new([hidden, text]));
        using var stream = new MemoryStream();
        RenderedReportFile.Save(new RenderedReport("Receipt", new([page])), stream);
        stream.Position = 0;
        var reopened = RenderedReportFile.Load(stream);
        var hit = Assert.Single(new ReportTextSearch("Sample").Find(reopened).Single().Matches);
        Assert.Equal(1, hit.PrimitiveIndex);
        Assert.Equal(inner, hit.Bounds);
    }

    [Fact]
    public void Find_EmptySource_ReturnsNoBatches()
    {
        Assert.Empty(new ReportTextSearch("text").Find(new RenderedReport("Empty", new([]))));
        Assert.Throws<ArgumentException>(() => new ReportTextSearch(" "));
    }

    [Fact]
    public void Find_InterruptedBatch_StopsAndResumesAfterLastMatch()
    {
        var report = Document(new string('x', 101), "xx");
        using var cancellation = new CancellationTokenSource();
        var search = new ReportTextSearch("x");
        using var iterator = search.Find(report, cancellationToken: cancellation.Token).GetEnumerator();
        Assert.True(iterator.MoveNext());
        var first = iterator.Current;
        Assert.Equal(50, first.Matches.Count);
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => iterator.MoveNext());
        var rest = search.Find(report, first.Matches[^1]).SelectMany(batch => batch.Matches).ToArray();
        Assert.Equal(53, rest.Length);
        Assert.Equal(50, rest[0].Start);
        Assert.Equal(1, rest[^1].PrimitiveIndex);
        Assert.Equal(1, rest[^1].Start);
    }
}
