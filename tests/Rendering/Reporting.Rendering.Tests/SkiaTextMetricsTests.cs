using Reporting.Fonts;
using Reporting.Geometry;
using Reporting.Rendering.Skia;
using Reporting.Styling;
using Xunit;

namespace Reporting.Rendering.Tests;

public sealed class SkiaTextMetricsTests
{
    [Theory]
    [InlineData(72)]
    [InlineData(144)]
    public void Measure_ManyFontSizesAndLineBreaks_MatchesUncachedRenderer(float dpi)
    {
        using var context = new SkiaRenderingContext(dpi);
        for (int i = 0; i < 70; i++)
        {
            var style = new TextStyle(new Font("Arial", 8 + i * 0.25, FontStyle.Bold), Color.Black);
            foreach (var text in new[] { "North Studio ", "A\r\nB", "End\r", "", "e\u0301" })
            {
                var expected = SkiaPrimitiveRenderer.MeasureText(text, style, null, dpi);
                Assert.Equal(expected, context.Measure(text, style));
                Assert.Equal(expected, context.MeasureText(text, style, 200.Mm()));
            }
            var wrapped = SkiaPrimitiveRenderer.MeasureText("North Studio", style, 10.Mm(), dpi);
            Assert.Equal(wrapped, context.Measure("North Studio", style, 10.Mm()));
        }
    }

    [Fact]
    public void Measure_CachedFamilyWithStrictResolver_EnforcesCurrentScope()
    {
        using var context = new SkiaRenderingContext();
        var style = new TextStyle(new Font("Omni Missing Font 27183", 11), Color.Black);
        var size = context.Measure("Order", style);
        var ascent = context.MeasureAscent(style);
        using (ReportFonts.Use(new ReportFontBuilder().UseStrictMode().Build()))
        {
            Assert.Throws<InvalidOperationException>(() => context.Measure("Order", style));
            Assert.Throws<InvalidOperationException>(() => context.MeasureAscent(style));
        }
        Assert.Equal(size, context.Measure("Order", style));
        Assert.Equal(ascent, context.MeasureAscent(style));
    }
}
