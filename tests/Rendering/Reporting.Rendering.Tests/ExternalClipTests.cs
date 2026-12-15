using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Rendering.Fluent;
using Xunit;

namespace Reporting.Rendering.Tests;

public sealed class ExternalClipTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Clip_NestedCallbackThrows_RestoresExternalContext(bool supportsClipping)
    {
        using ExternalDrawingContext context = supportsClipping ? new ExternalClippingContext() : new ExternalDrawingContext();
        var outer = new Rectangle(0.Mm(), 0.Mm(), 50.Mm(), 40.Mm());
        var inner = new Rectangle(1.Mm(), 2.Mm(), 10.Mm(), 15.Mm());
        context.DrawPage(PageSetup.A4Portrait, page =>
        {
            Assert.Same(context, page.Context);
            Assert.Equal(supportsClipping, page.Context is IClippingRenderingContext);
            page.Clip(outer, parent =>
            {
                Assert.Throws<InvalidOperationException>(() => parent.Clip(inner, child =>
                {
                    child.Context.DrawText("nested", outer, TextStyle.Default);
                    throw new InvalidOperationException("Stop inner drawing.");
                }, 2.Mm()));
                parent.Context.DrawText("outer", outer, TextStyle.Default);
            });
            page.Context.DrawText("outside", outer, TextStyle.Default);
        });
        var items = context.Report.Pages[0].Primitives;
        Assert.Equal(3, items.Count);
        Assert.Null(items[2].ClipBounds);
        Assert.Empty(items[1].AdditionalClips);
        if (supportsClipping)
        {
            Assert.Equal(outer, items[0].ClipBounds);
            Assert.Equal(outer, items[1].ClipBounds);
            Assert.Equal(inner, Assert.Single(items[0].AdditionalClips).Bounds);
        }
        else
        {
            Assert.All(items, item => Assert.Null(item.ClipBounds));
            Assert.Empty(items[0].AdditionalClips);
        }
    }
}
