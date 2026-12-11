using System.Globalization;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout.Internal;
using Reporting.Styling;
using Xunit;

namespace Reporting.Layout.Tests;

public sealed class CompoundPropertyBindingTests
{
    [Fact]
    public void Apply_NestedBindingsOnAbsentBorder_MaterializesOnlyTheRequestedSides()
    {
        var box = new TextBoxElement { Expression = "1" };
        var result = PropertyPathBinder.Apply(box, "Style.Border.Top.Color", "#123456", CultureInfo.InvariantCulture);
        result = PropertyPathBinder.Apply(result, "Style.Border.Left.Style", "Dashed", CultureInfo.InvariantCulture);
        Assert.Equal(Border.None with
        {
            Top = BorderSide.None with { Color = new Color(0x12, 0x34, 0x56, 255) },
            Left = BorderSide.None with { Style = BorderLineStyle.Dashed }
        }, result.Style.Border);
        Assert.Null(box.Style.Border);
    }

    [Fact]
    public void Apply_NestedPaddingOnAbsentStruct_PreservesOtherEdges()
    {
        var box = new LabelElement { Text = "Orders" };
        var padded = PropertyPathBinder.Apply(box, "Style.Padding.Left", Unit.FromMm(2), CultureInfo.InvariantCulture);
        Assert.Equal(Thickness.Zero with { Left = Unit.FromMm(2) }, padded.Style.Padding);
        Assert.Null(box.Style.Padding);
    }
}
