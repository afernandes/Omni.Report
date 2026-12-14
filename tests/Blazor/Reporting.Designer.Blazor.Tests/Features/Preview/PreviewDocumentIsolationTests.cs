using Bunit;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Web;
using Reporting.DataSources;
using Reporting.DataSources.Enumerable;
using Reporting.Designer.Blazor.ViewModels;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class PreviewDocumentIsolationTests : BunitContext
{
    [Theory]
    [InlineData("switch")]
    [InlineData("replace")]
    [InlineData("escape")]
    public async Task OnPreview_ReadingInterrupted_DoesNotPublishLateDocument(string action)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var state = new DesignerState();
        state.Parameters.Clear();
        state.DataSources.Clear();
        state.DataSources.Add(new DesignerDataSource("Orders", []));
        state.Report.FindBand(DesignerBandKind.Detail)!.DataSetName = "Orders";
        var source = new GatedPreviewSource(new EnumerableDataSource<string>("Orders", ["A"]));
        state.PreviewDataRegistry = new DataSourceRegistry();
        state.PreviewDataRegistry.Register(source);
        var component = Render<ReportDesigner>(parameters => parameters.Add(d => d.InitialState, state));
        var pending = component.Find(".view-tabs button:last-child").ClickAsync(new());
        await source.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (action == "switch")
            await component.InvokeAsync(() => state.OpenNewDocument("Other"));
        else if (action == "replace")
            await component.InvokeAsync(() => state.ReplaceActiveReport(new ReportDefinitionViewModel("Other")));
        else
            await component.Find(".report-designer").KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });

        // The source is still gated. Only cancellation can release the pending read.
        await pending.WaitAsync(TimeSpan.FromSeconds(5));
        state.IsPreviewing.Should().BeFalse();
        component.FindAll(".preview-region").Should().BeEmpty();
    }
}
