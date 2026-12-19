using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class SourceWizardTests : BunitContext
{
    public SourceWizardTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Fact]
    public void Apply_CustomProvider_PreservesBindingAndDoesNotPersistSample()
    {
        var entry = new CatalogSource("external", "public.orders", "Orders", _ => true,
            (_, _) => ValueTask.FromResult<IReportDataSource>(JsonTable.Sample(
                """{"items":[{"Id":"001","Name":"Private"},{"Id":"002","Price":1.20}]}""")));
        Services.AddSingleton(new SourceCatalog([entry]));
        DesignerDataSource? applied = null;
        var component = Render<SourceWizard>(options => options
            .Add(wizard => wizard.Source, new DesignerDataSource("Orders", []))
            .Add(wizard => wizard.IsNew, true)
            .Add(wizard => wizard.Applied, source => applied = source));
        component.Find(".source-choices button").Click();
        component.FindAll(".source-actions button").Last().Click();
        Assert.Equal(3, component.FindAll(".source-column").Count);
        component.FindAll(".source-column input[type=checkbox]")[1].Change(false);
        component.Find(".source-apply").Click();
        var definition = Assert.IsType<DesignerDataSource>(applied).ToDefinition();
        Assert.Equal("items", definition.Binding!.Collection);
        Assert.Equal("external", definition.Binding.Provider);
        Assert.Equal(["Id", "Price"], definition.Fields.Select(field => field.Name));
        Assert.Equal(definition, DesignerDataSource.FromDefinition(definition).ToDefinition());
        var report = CodeFirst.ReportBuilder.Create("Orders").DataSource("Orders", definition.Binding, definition.Fields.ToArray()).Build();
        var bytes = new OmniJsonSerializer().SaveToBytes(report.Definition);
        Assert.DoesNotContain("Private", System.Text.Encoding.UTF8.GetString(bytes));
        Assert.Equal(definition, Assert.Single(report.Definition.DataSources));
    }

    [Fact]
    public void Open_MissingResource_PreservesDefinitionAndNeverOffersFallbackOnApply()
    {
        var source = DesignerDataSource.FromDefinition(new DataSourceDefinition("Orders")
        {
            Binding = new SourceBinding("external", "missing")
        });
        var component = Render<SourceWizard>(options => options.Add(wizard => wizard.Source, source));
        Assert.Contains("unavailable", component.Find("[role=alert]").TextContent);
        Assert.Empty(component.FindAll(".source-apply"));
        Assert.Equal("missing", source.ToDefinition().Binding!.Resource);
    }

    [Fact]
    public async Task ChangeSource_LateResponse_DoesNotReplaceCurrentColumns()
    {
        var pending = new TaskCompletionSource<IReportDataSource>(TaskCreationOptions.RunContinuationsAsynchronously);
        var slow = new CatalogSource("test", "slow", "Slow", _ => true, (_, _) => new(pending.Task));
        var fast = new CatalogSource("test", "fast", "Fast", _ => true,
            (_, _) => ValueTask.FromResult<IReportDataSource>(JsonTable.Sample("""[{"New":1}]""")));
        Services.AddSingleton(new SourceCatalog([slow, fast]));
        var component = Render<SourceWizard>(options => options
            .Add(wizard => wizard.Source, new DesignerDataSource("Orders", []))
            .Add(wizard => wizard.IsNew, true));
        component.Find(".source-choices button").Click();
        var loading = component.FindAll(".source-actions button").Last().ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        component.WaitForAssertion(() => Assert.Contains("Stop", component.Markup));
        component.Find(".source-actions button").Click();
        component.FindAll(".source-choices button")[1].Click();
        component.FindAll(".source-actions button").Last().Click();
        pending.SetResult(JsonTable.Sample("""[{"Old":2}]"""));
        await loading;
        Assert.Contains("New", component.Find(".source-column").TextContent);
        Assert.DoesNotContain("Old", component.Markup);
    }

    [Fact]
    public void Apply_HttpLocalSample_DoesNotConnectOrSaveTransientValues()
    {
        var calls = 0;
        var entry = new CatalogSource("external-api", "api", "Orders", _ => true, (_, _) =>
        {
            calls++;
            throw new InvalidOperationException();
        })
        {
            Arguments = [new("Store", typeof(string))],
            UsesHttpGet = true,
            SampleFormat = SourceSampleFormat.Json,
            HttpArguments = [new("Store", typeof(string), HttpArgumentLocation.Route)]
        };
        Services.AddSingleton(new SourceCatalog([entry]));
        DesignerDataSource? applied = null;
        var component = Render<SourceWizard>(options => options
            .Add(wizard => wizard.Source, new DesignerDataSource("Orders", []))
            .Add(wizard => wizard.IsNew, true)
            .Add(wizard => wizard.Parameters, [new DesignerParameter("Branch", DesignerFieldType.Text)])
            .Add(wizard => wizard.Applied, source => applied = source));
        component.Find(".source-choices button").Click();
        component.Find(".test-argument").Input("Private");
        component.Find(".review input").Change(true);
        component.Find("textarea").Input("""[{"Name":"Example"}]""");
        component.FindAll(".source-actions button").Last().Click();
        component.Find(".source-argument select").Change("Branch");
        component.Find(".source-apply").Click();
        var source = Assert.IsType<DesignerDataSource>(applied);
        var definition = source.ToDefinition();
        Assert.Equal("Branch", definition.Binding!.Arguments["Store"]);
        Assert.Equal("Name", Assert.Single(definition.Fields).Name);
        var reopened = Render<SourceWizard>(options => options.Add(wizard => wizard.Source, source));
        Assert.DoesNotContain("Private", reopened.Markup);
        Assert.DoesNotContain("Example", reopened.Markup);
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task Apply_ExternalProvider_MatchesCodeFirstAfterReopeningWithFreshValues()
    {
        var product = "PrivateMarker";
        var entry = new CatalogSource("warehouse", "current", "Inventory", _ => true,
            (_, _) => ValueTask.FromResult<IReportDataSource>(JsonTable.Sample(
                $$$"""[{"Product":"{{{product}}}","Amount":12.50,"Date":"2026-05-03","Discount":null}]""")));
        var catalog = new SourceCatalog([entry]);
        Services.AddSingleton(catalog);
        DesignerDataSource? applied = null;
        var view = Render<SourceWizard>(options => options
            .Add(wizard => wizard.Source, new DesignerDataSource("Items", []))
            .Add(wizard => wizard.IsNew, true)
            .Add(wizard => wizard.Applied, source => applied = source));
        view.Find(".source-choices button").Click();
        view.FindAll(".source-actions button").Last().Click();
        view.Find(".source-column input:not([type=checkbox])").Change("Title");
        view.Find(".source-apply").Click();
        var designed = Assert.IsType<DesignerDataSource>(applied).ToDefinition();
        var binding = entry.Bind() with
        {
            Paths = new(new Dictionary<string, string>
            {
                ["Title"] = "Product",
                ["Amount"] = "Amount",
                ["Date"] = "Date",
                ["Discount"] = "Discount"
            })
        };
        var report = CodeFirst.ReportBuilder.Create("Sales")
            .DataSource("Items", binding, new DataField("Title", typeof(string)),
                new DataField("Amount", typeof(decimal)), new DataField("Date", typeof(DateTime)),
                new DataField("Discount", typeof(string)))
            .Build();
        Assert.Equal(designed, Assert.Single(report.Definition.DataSources));
        foreach (var serializer in new IReportSerializer[] { new OmniPackageSerializer(), new OmniJsonSerializer() })
        {
            var bytes = serializer.SaveToBytes(report.Definition);
            var copy = serializer.LoadFromBytes(bytes);
            Assert.Equal(designed, Assert.Single(copy.DataSources));
            Assert.DoesNotContain("PrivateMarker", System.Text.Encoding.UTF8.GetString(new OmniJsonSerializer().SaveToBytes(copy)));
            product = "Fresh";
            var registry = new DataSourceRegistry { Catalog = catalog };
            var source = registry.Resolve(copy.DataSources, new Dictionary<string, object?>()).Get("Items");
            await using var rows = source.ReadAsync().GetAsyncEnumerator();
            Assert.True(await rows.MoveNextAsync());
            Assert.Equal("Fresh", rows.Current["Title"]);
            Assert.Equal(12.50m, rows.Current["Amount"]);
            Assert.Equal(new DateTime(2026, 5, 3), rows.Current["Date"]);
            Assert.Null(rows.Current["Discount"]);
            Assert.False(await rows.MoveNextAsync());
        }
    }
}
