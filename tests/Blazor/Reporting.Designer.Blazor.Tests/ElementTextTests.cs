using Reporting.Common;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ElementTextTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Clone_StyledTextBox_PreservesContentAndIndependentSizing(bool grow, bool shrink)
    {
        var source = new TextBoxElement
        {
            Bounds = new(0.Mm(), 0.Mm(), 30.Mm(), 8.Mm()),
            Expression = "Fields.Amount",
            TextRuns = EquatableArray.Create(new TextRun("Total "), new TextRun("Fields.Amount")),
            CanGrow = grow,
            CanShrink = shrink,
            Style = new Style(
                Font: new Font("Verdana", 12, FontStyle.Bold | FontStyle.Strikeout),
                HorizontalAlignment: HorizontalAlignment.Right,
                VerticalAlignment: VerticalAlignment.Middle,
                WordWrap: false,
                Format: "C2")
        };
        var item = ElementViewModel.FromElement(source);
        item.SetPropertyExpression("Style.Font.Size", "Fields.Size");
        var copy = item.Clone();
        var saved = Assert.IsType<TextBoxElement>(copy.ToElement());

        Assert.Equal(source.Expression, saved.Expression);
        Assert.Equal(source.TextRuns, saved.TextRuns);
        Assert.Equal(source.Style, saved.Style);
        Assert.Equal(grow, saved.CanGrow);
        Assert.Equal(shrink, saved.CanShrink);
        Assert.Equal("Fields.Size", saved.PropertyExpressions["Style.Font.Size"]);

        var changes = 0;
        copy.Changed += () => changes++;
        copy.Expression = "Fields.Price";
        copy.CanGrow = !grow;
        copy.CanShrink = !shrink;
        copy.IsItalic = true;
        copy.WordWrap = true;
        copy.WordWrap = true;
        Assert.Equal(5, changes);
        var original = Assert.IsType<TextBoxElement>(item.ToElement());
        Assert.Equal(source.Expression, original.Expression);
        Assert.Equal(source.Style, original.Style);
        Assert.Equal(grow, original.CanGrow);
        Assert.Equal(shrink, original.CanShrink);
    }
}
