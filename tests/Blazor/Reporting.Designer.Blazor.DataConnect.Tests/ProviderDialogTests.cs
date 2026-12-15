using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Xunit;

namespace Reporting.Designer.Blazor.DataConnect.Tests;

public sealed class ProviderDialogTests : BunitContext
{
    [Fact]
    public void Render_ExternalProvider_CanSelectAndTestConnection()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var provider = new ExternalDatabaseProvider();
        Services.AddSingleton<DesignerDatabaseProvider>(provider);
        Services.AddOmniReportDesignerDataConnect();
        var dialog = Render<DataSourceEditorDialog>(parameters => parameters
            .Add(component => component.Visible, true)
            .Add(component => component.Source, new DesignerDataSource("Inventory", [])));
        var picker = dialog.Find(".ds-head-kind select");
        Assert.Contains("Warehouse", picker.TextContent);
        picker.Change(provider.Info.Kind.ToString());
        var connection = dialog.Find("textarea[rows='3']");
        Assert.Equal(provider.Info.ConnectionHint, connection.GetAttribute("placeholder"));
        connection.Input("Data Source=:memory:");
        dialog.Find(".ds-actions-row button").Click();
        dialog.WaitForAssertion(() => Assert.Equal(1, provider.Disposals));
    }
}
