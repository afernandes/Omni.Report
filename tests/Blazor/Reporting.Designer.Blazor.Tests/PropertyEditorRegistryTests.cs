using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Omni.Blazor.Components;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.PropertyEditing;
using Reporting.Designer.Blazor.PropertyEditing.Editors;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Samples.PropertyEditors;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class PropertyEditorRegistryTests : BunitContext, IAsyncLifetime
{
    public PropertyEditorRegistryTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    Task IAsyncLifetime.InitializeAsync() => Task.CompletedTask;
    Task IAsyncLifetime.DisposeAsync() => DisposeAsync().AsTask();

    [Fact]
    public async Task ForProperty_ExternalCalendar_ChangesOnlyTheRegisteredDate()
    {
        Services.AddDeliveryWindowEditors();
        var original = new DeliveryWindow { StartsOn = new(2026, 3, 10) };
        ReportElement model = original;
        string? requested = null;
        var section = Render<PropertyGridMetaSection>(p => p
            .Add(x => x.Model, model)
            .Add(x => x.ModelChanged, updated => model = updated)
            .Add(x => x.OnEditExpression, path => requested = path));

        Assert.Single(section.FindComponents<BusinessCalendarEditor>());
        Assert.Single(section.FindAll("[data-property=StartsOn] input[type=date]"));
        var calendar = section.FindComponent<OmniDatePicker<DateOnly?>>();
        await section.InvokeAsync(() => calendar.Instance.ValueChanged.InvokeAsync(new DateOnly(2026, 3, 13)));
        Assert.Equal(new DateOnly(2026, 3, 13), ((DeliveryWindow)model).ExpiresOn);
        Assert.Equal(original.StartsOn, ((DeliveryWindow)model).StartsOn);
        Assert.Null(original.ExpiresOn);
        section.Find("[data-property=ExpiresOn] .property-fx").Click();
        Assert.Equal(nameof(DeliveryWindow.ExpiresOn), requested);

        section.Render(p => p.Add(x => x.Model, model with
        {
            PropertyExpressions = new(new Dictionary<string, string> { ["ExpiresOn"] = "Parameters.CutoffDate" }),
        }).Add(x => x.ModelChanged, value => model = value));
        Assert.Empty(section.FindComponents<BusinessCalendarEditor>());
        section.Find("[data-property=ExpiresOn] button[title='Remove expression (use fixed value)']").Click();
        Assert.Empty(model.PropertyExpressions);
        Assert.Equal(new DateOnly(2026, 3, 13), ((DeliveryWindow)model).ExpiresOn);
        section.Render(p => p.Add(x => x.Model, model).Add(x => x.ModelChanged, value => model = value));
        await section.InvokeAsync(() => section.FindComponent<OmniDatePicker<DateOnly?>>().Instance.ValueChanged.InvokeAsync(null));
        Assert.Null(((DeliveryWindow)model).ExpiresOn);
    }

    [Fact]
    public void Resolve_HostOverrideAndAttribute_TakePrecedenceOverType()
    {
        Services.AddOmniReportPropertyEditors(editors => editors
            .Register<MultilinePropertyEditor>("long-text")
            .ForType<string>("long-text")
            .ForProperty<TextBoxElement, string?>(box => box.Style.Format, "text"));
        var box = ElementViewModel.FromElement(new TextBoxElement { Expression = "Sales" });
        var grid = Render<PropertyGrid>(p => p.Add(x => x.Element, box));
        Assert.Single(grid.FindAll("[data-property='Style.Format'] input[type=text]"));
        Assert.Contains("<textarea", grid.Find("[data-property=Expression]").OuterHtml);
        Assert.Single(grid.FindAll("[data-property=Expression] .property-fx"));

        var other = Render<PropertyGridMetaSection>(p => p.Add(x => x.Element, new ElementViewModel(DesignerElementKind.Label, "label")));
        Assert.NotEmpty(other.FindAll("[data-property='Style.Format'] select"));
    }

    [Fact]
    public async Task Edit_RegisteredEditor_PreservesUndoAndRedo()
    {
        Services.AddOmniReportPropertyEditors(editors => editors.ForProperty<LabelElement, string>(label => label.Text, "textarea"));
        var element = ElementViewModel.FromElement(new LabelElement { Text = "Before" });
        var history = new CommandHistory();
        var grid = Render<CascadingValue<CommandHistory>>(p => p
            .Add(x => x.Value, history)
            .AddChildContent<PropertyGrid>(child => child.Add(x => x.Element, element)));
        grid.Find("[data-property=Text] textarea").Change("After");
        Assert.Equal("After", element.Text);
        Assert.True(await grid.InvokeAsync(history.Undo));
        Assert.Equal("Before", element.Text);
        Assert.False(history.CanUndo);
        Assert.True(await grid.InvokeAsync(history.Redo));
        Assert.Equal("After", element.Text);
    }

    [Fact]
    public void Resolve_UnknownEditor_DisplaysDiagnosticAndKeepsFx()
    {
        Services.AddOmniReportPropertyEditors(editors => editors.ForProperty<DeliveryWindow, DateOnly?>(item => item.StartsOn, "missing-calendar"));
        var section = Render<PropertyGridMetaSection>(p => p.Add(x => x.Model, new DeliveryWindow()));
        Assert.Contains("missing-calendar", section.Find("[data-property=StartsOn] [role=alert]").TextContent);
        Assert.Single(section.FindAll("[data-property=StartsOn] .property-fx"));
    }

    [Fact]
    public void Resolve_UnconfiguredHost_UsesNativeDateForBothProperties()
    {
        var section = Render<PropertyGridMetaSection>(p => p.Add(x => x.Model, new DeliveryWindow()));
        Assert.Equal(2, section.FindAll("input[type=date]").Count);
        Assert.All(section.FindAll("[data-property]"), row => Assert.Single(row.QuerySelectorAll(".property-fx")));
    }

    [Fact]
    public void ForProperty_InvalidSelector_RejectsTheRegistration()
    {
        var registry = new PropertyEditorRegistry();
        Assert.Throws<ArgumentException>(() => registry.ForProperty<DeliveryWindow, int>(window => window.GetHashCode(), "number"));
    }
}
