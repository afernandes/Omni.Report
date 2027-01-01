using Bunit;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Paper;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class PageFormEditorTests : BunitContext
{
    private readonly DesignerState _state = new();

    public PageFormEditorTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var form = new PageForm(Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAYAAADED76LAAAAFElEQVR4nGP4z8DQgIwZ0MHIUAAASN4v4QczbScAAAAASUVORK5CYII="))
        {
            Destinations = PageFormDestination.Digital,
            Expressions = new PageFormExpressions { Visible = "Page.Number = 1" }
        };
        _state.LoadDefinition(_state.Report.Build() with { PageSetup = PageSetup.A4Portrait with { Form = form } });
    }

    private IRenderedComponent<PageSetupDialog> Open()
    {
        var dialog = Render<PageSetupDialog>(p => p.Add(c => c.Visible, true)
            .Add(c => c.State, _state).Add(c => c.InitialPageSetup, _state.Report.PageSetup));
        dialog.Find("[id$='-form-tab']").Click();
        return dialog;
    }

    [Fact]
    public void Apply_PageExpression_RestoresBindingAndRecordsOneUndo()
    {
        var dialog = Open();
        Assert.Equal("Page.Number = 1", dialog.Find(".form-editor .line input").GetAttribute("value"));
        dialog.Find(".form-editor .line input").Change("Fields.Amount");
        Assert.True(dialog.Find(".dlg-foot .primary").HasAttribute("disabled"));
        dialog.Find(".form-editor .line input").Change("Page.Number = 2");
        dialog.Find("[data-form-area]").Change("Manual");
        dialog.Find("[data-form-length=Width]").Change("500");
        Assert.True(dialog.Find(".dlg-foot .primary").HasAttribute("disabled"));
        Assert.True(dialog.Find("[id$='-watermark-tab']").HasAttribute("disabled"));
        dialog.Find("[data-form-length=Width]").Change("80");
        Assert.False(dialog.Find("[id$='-watermark-tab']").HasAttribute("disabled"));
        dialog.Find(".dlg-foot .primary").Click();
        Assert.Equal("Page.Number = 2", _state.Report.PageSetup.Form!.Expressions!.Visible);
        Assert.True(_state.History.Undo());
        Assert.Equal(PageFormArea.Page, _state.Report.PageSetup.Form!.Area);
        Assert.Equal("Page.Number = 1", _state.Report.PageSetup.Form.Expressions!.Visible);
        Assert.True(_state.History.Redo());
        Assert.Equal(PageFormArea.Manual, _state.Report.PageSetup.Form!.Area);
    }

    [Fact]
    public void Cancel_RemoveFormAfterPreview_PreservesDefinition()
    {
        var dialog = Open();
        var revision = _state.History.Revision;
        Assert.NotNull(dialog.Find(".proof img"));
        dialog.Find(".choices button:last-child").Click();
        Assert.Empty(dialog.FindAll(".proof img"));
        dialog.Find(".form-editor .remove").Click();
        Assert.Empty(dialog.FindAll(".proof"));
        dialog.Find(".dlg-foot button").Click();
        Assert.Equal(revision, _state.History.Revision);
        Assert.NotNull(_state.Report.PageSetup.Form);
    }
}
