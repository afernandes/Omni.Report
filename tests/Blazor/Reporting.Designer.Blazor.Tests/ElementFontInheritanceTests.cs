using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ElementFontInheritanceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Paste_NamedStyle_PreservesFontSourceAcrossUndoAndRedo(bool inherited)
    {
        var state = new DesignerState();
        var band = state.Report.FindBand(DesignerBandKind.Detail)!;
        var font = inherited ? null : new Font("Arial", 10);
        var original = ElementViewModel.FromElement(new LabelElement
        {
            Text = "Title",
            Bounds = new(0.Mm(), 0.Mm(), 30.Mm(), 8.Mm()),
            Style = new Style(Font: font, BasedOn: "Body")
        });
        band.Elements.Add(original);
        state.SelectedElement = original;
        var commands = new SelectionCommands(state);

        commands.Copy();
        commands.Paste();

        var copy = state.SelectedElement!;
        Assert.NotSame(original, copy);
        Assert.Equal(font, copy.ToElement().Style.Font);
        state.History.Undo();
        Assert.Same(original, Assert.Single(band.Elements));
        state.History.Redo();
        Assert.Contains(copy, band.Elements);
        Assert.Equal("Body", copy.ToElement().Style.BasedOn);
        Assert.Equal(font, copy.ToElement().Style.Font);
        copy.FontSize = 14;
        Assert.Equal(14, copy.ToElement().Style.Font!.Size);
        Assert.Equal(font, original.ToElement().Style.Font);
    }
}
