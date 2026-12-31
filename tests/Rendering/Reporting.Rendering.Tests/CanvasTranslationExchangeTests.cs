using Reporting.Globalization;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering.Fluent;
using Xunit;

namespace Reporting.Rendering.Tests;

public sealed class CanvasTranslationExchangeTests
{
    [Fact]
    public void DrawPage_ImportedCatalog_UsesApprovedPatternsAndWatermark()
    {
        TranslationSource[] sources = [
            TranslationSource.Pattern("order", "Order {0}"),
            new("Page.Watermark.Text", "Draft")
        ];
        var sender = new TranslationCatalog(sources, [
            new("fr", "order", "Order {0}", "Commande {0}"),
            new("fr", "Page.Watermark.Text", "Draft", "Brouillon")
        ]);
        var snapshot = new TranslationCatalog(sources).ReviewJson(sender.ExportJson()).Apply();
        var messages = new ReportLanguage("fr-CA").Bind(snapshot.Entries);
        var watermark = new PageWatermark { Text = new("Draft") };
        var setup = PageSetup.A4Portrait with { Watermark = watermark.Localize(messages) };
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        recorder.DrawPage(setup, page => page.Text(messages.Tr("order", 42), text => text.Size(60, 10)));
        var page = Assert.Single(recorder.ToRenderedReport().Pages);
        Assert.Equal("Brouillon", page.PageSetup.Watermark!.Text!.Value);
        Assert.Equal("Commande 42", Assert.Single(page.Primitives.OfType<DrawTextPrimitive>()).Text);
    }
}
