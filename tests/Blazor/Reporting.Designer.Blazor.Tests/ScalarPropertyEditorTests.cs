using Bunit;
using Reporting.Designer.Blazor.Components;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ScalarPropertyEditorTests : BunitContext
{
    [Fact]
    public void Edit_DecimalLiteral_PreservesAllDigits()
    {
        var model = new ScalarEditorElement();
        var grid = Render<PropertyGridMetaSection>(p => p.Add(x => x.Model, model)
            .Add(x => x.ModelChanged, value => model = (ScalarEditorElement)value));
        grid.Find("[data-property=Amount] input").Change("9007199254740993.75");
        Assert.Equal(9007199254740993.75m, model.Amount);
        Assert.Empty(grid.FindAll("[data-property=InternalCode]"));
    }

    [Fact]
    public void Edit_DateTimeOffset_PreservesExistingOffsetAndSupportsNull()
    {
        var model = new ScalarEditorElement { Timestamp = new DateTimeOffset(2026, 3, 10, 9, 0, 0, TimeSpan.FromHours(-3)) };
        var grid = Render<PropertyGridMetaSection>(p => p.Add(x => x.Model, model)
            .Add(x => x.ModelChanged, value => model = (ScalarEditorElement)value));
        grid.Find("[data-property=Timestamp] input").Change("2026-03-12T17:45");
        Assert.Equal(TimeSpan.FromHours(-3), model.Timestamp!.Value.Offset);
        Assert.Equal(17, model.Timestamp.Value.Hour);
        grid.Find("[data-property=Timestamp] input").Change("");
        Assert.Null(model.Timestamp);
    }
}
