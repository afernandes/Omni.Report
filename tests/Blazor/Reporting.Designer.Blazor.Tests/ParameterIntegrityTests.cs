using Bunit;
using Reporting.CodeFirst;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Parameters;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ParameterIntegrityTests : BunitContext
{
    private readonly DesignerState _state = new();

    public ParameterIntegrityTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _state.Parameters.Clear();
        _state.DataSources.Clear();
    }

    private IRenderedComponent<ParameterEditorDialog> Editor() =>
        Render<ParameterEditorDialog>(p => p.Add(x => x.Parameters, _state.Parameters)
            .Add(x => x.Document, _state.ActiveTab)
            .Add(x => x.DataSources, _state.DataSources)
            .AddCascadingValue(_state.History));

    [Fact]
    public async Task Rename_StructuredUses_UpdatesOnlyReferencesAndUndoesTogether()
    {
        var source = new DesignerDataSource("Sales", []) { Sql = "select @Region" };
        source.SqlParameters.Add(new DesignerSqlParameter("@Region", "Region"));
        _state.DataSources.Add(source);
        var region = new DesignerParameter("Region", DesignerFieldType.Text, "West");
        _state.Parameters.Add(region);
        _state.Parameters.Add(new("City", DesignerFieldType.Text)
        {
            AvailableValuesDependsOn = "Region",
            AvailableValuesDataSet = "Cities",
            AvailableValuesValueField = "Name",
            AvailableValuesFilterField = "Region"
        });
        _state.Parameters.Add(new("Other", DesignerFieldType.Text) { DefaultValueExpression = "Parameters.Region" });
        _state.Parameters.Add(new("Caption", DesignerFieldType.Text) { DefaultValueExpression = "Parameters.Other" });
        var band = _state.Report.FindBand(DesignerBandKind.Detail)!;
        band.FilterExpression = "Fields.Region = Parameters.Region";
        var label = new ElementViewModel(DesignerElementKind.Label, "regionLabel")
        {
            Text = "Parameters.Region: {Parameters.Region} / {Parameters.RegionId}"
        };
        label.SetPropertyExpression("Visible", "Parameters.Region != 'Parameters.Region'");
        band.AddElement(label);
        var cache = _state.ActiveTab.ParameterValues;
        cache["Region"] = "East";
        cache["City"] = "Boston";
        cache["Other"] = "East";
        cache["Caption"] = "East";
        cache["Independent"] = "Keep";
        var editor = Editor();
        await editor.InvokeAsync(() => editor.Instance.Edit(region));
        editor.Find(".parameter-name").Input("Area");
        Assert.Contains("Label #1", editor.Find(".parameter-uses").TextContent);
        Assert.Contains("Review manually", editor.Find(".parameter-uses").TextContent);
        Assert.Equal("Region", source.SqlParameters[0].ReportParameter);
        editor.Find(".parameter-apply").Click();
        Assert.Equal("Area", source.SqlParameters[0].ReportParameter);
        Assert.Equal("select @Region", source.Sql);
        Assert.Equal("Area", _state.Parameters[1].AvailableValuesDependsOn);
        Assert.Equal("Parameters.Area", _state.Parameters[2].DefaultValueExpression);
        Assert.Equal("Fields.Region = Parameters.Area", band.FilterExpression);
        Assert.Equal("Parameters.Region: {Parameters.Area} / {Parameters.RegionId}", label.Text);
        Assert.Equal("Parameters.Area != 'Parameters.Region'", label.GetPropertyExpression("Visible"));
        Assert.Equal("Independent", Assert.Single(cache).Key);

        cache["Area"] = "West";
        await editor.InvokeAsync(() => _state.History.Undo());
        Assert.Equal("Region", source.SqlParameters[0].ReportParameter);
        Assert.Equal("Region", _state.Parameters[1].AvailableValuesDependsOn);
        Assert.Equal("Fields.Region = Parameters.Region", band.FilterExpression);
        Assert.Equal("Independent", Assert.Single(cache).Key);
        await editor.InvokeAsync(() => _state.History.Redo());
        Assert.Equal("Area", _state.Parameters[0].Name);
        Assert.Equal("Area", _state.Parameters[1].AvailableValuesDependsOn);
    }

    [Fact]
    public async Task Delete_ReferencedParameter_ShowsLocationAndCancellationKeepsDefinition()
    {
        var first = new DesignerParameter("Region", DesignerFieldType.Text);
        _state.Parameters.Add(first);
        _state.Variables.Add(new("Zone", "Parameters.Region"));
        var editor = Editor();
        await editor.InvokeAsync(() => editor.Instance.Delete(first));
        Assert.Contains("Zone", editor.Find(".parameter-uses").TextContent);
        editor.Find(".dlg-foot button").Click();
        Assert.Same(first, Assert.Single(_state.Parameters));
        Assert.False(_state.History.CanUndo);
    }

    [Fact]
    public async Task Apply_CyclicCascade_RejectsSameGraphAsCodeFirst()
    {
        var options = ParameterAvailableValues.FromCascadingQuery("Cities", "Id", "State", "State");
        var reverse = ParameterAvailableValues.FromCascadingQuery("States", "Id", "City", "City");
        var error = Assert.Throws<InvalidOperationException>(() => ReportBuilder.Create("Cycle")
            .Parameters(p => p.Add<string>("City", availableValues: options)
                .Add<string>("State", availableValues: reverse)).Build());
        Assert.Contains("City → State → City", error.Message);
        _state.Parameters.Add(DesignerParameter.From(new("City", typeof(string), AvailableValues: options)));
        _state.Parameters.Add(DesignerParameter.From(new("State", typeof(string), AvailableValues: reverse)));
        var editor = Editor();
        await editor.InvokeAsync(() => editor.Instance.Edit(_state.Parameters[1]));
        editor.Find(".parameter-apply").Click();
        Assert.Equal(error.Message, editor.Find("[role=alert]").TextContent);
    }

    [Fact]
    public void Build_MissingParent_ReportsParameterPath()
    {
        var error = Assert.Throws<InvalidOperationException>(() => ReportBuilder.Create("Missing")
            .Parameters(p => p.Add<string>("City", availableValues:
                ParameterAvailableValues.FromCascadingQuery("Cities", "Id", "State", "Region"))).Build());
        Assert.Contains("City", error.Message);
        Assert.Contains("Region", error.Message);
    }

    [Fact]
    public void Save_MultipleTypedDefaults_PreservesCodeFirstTypesInBothFormats()
    {
        var report = ReportBuilder.Create("Options").Parameters(p => p
            .AddMultiple<int>("Ids", [2, 7])
            .AddMultiple<decimal>("Amounts", [1.25m, 10.50m])
            .AddExpression<DateTime>("Today", "Today()")).Build();
        _state.LoadDefinition(report.Definition);
        Assert.Equal("2\n7", _state.Parameters[0].DefaultValue);
        var restored = new DesignerState();
        restored.Load(_state.Save());
        Check(restored);
        restored.LoadRepJson(_state.SaveRepJson());
        Check(restored);

        static void Check(DesignerState state)
        {
            var parameters = state.BuildDefinition().Parameters;
            Assert.Equal(new[] { 2, 7 }, Assert.IsType<int[]>(parameters[0].DefaultValue));
            Assert.Equal(new[] { 1.25m, 10.50m }, Assert.IsType<decimal[]>(parameters[1].DefaultValue));
            Assert.Equal("Today()", parameters[2].DefaultValueExpression);
        }
    }

    [Fact]
    public async Task Apply_InvalidStaticValue_RejectsSameChoiceAsCodeFirst()
    {
        var options = ParameterAvailableValues.FromList(new Reporting.Parameters.ParameterValue("invalid"));
        var error = Assert.Throws<InvalidOperationException>(() => ReportBuilder.Create("Choice")
            .Parameters(p => p.Add<decimal>("Price", availableValues: options)).Build());
        _state.Parameters.Add(DesignerParameter.From(new("Price", typeof(decimal), AvailableValues: options)));
        var editor = Editor();
        await editor.InvokeAsync(() => editor.Instance.Edit(_state.Parameters[0]));
        editor.Find(".parameter-apply").Click();
        Assert.Equal(error.Message, editor.Find("[role=alert]").TextContent);
        Assert.False(_state.History.CanUndo);
    }

    [Fact]
    public void CheckFields_UnknownAndKnownSchemas_OnlyRejectsProvenMissingField()
    {
        var options = ParameterAvailableValues.FromCascadingQuery("Cities", "Id", "StateCode", "State");
        Assert.Null(ParameterDependencies.CheckFields(options, []));
        Assert.Contains("StateCode", ParameterDependencies.CheckFields(options, ["Id", "Name"]));
        Assert.Null(ParameterDependencies.CheckFields(options, ["Id", "StateCode"]));
    }

    [Fact]
    public void Check_OverriddenExpression_IgnoresUnusedDependency()
    {
        var parameter = new ReportParameter("Limit", typeof(int)) { DefaultValueExpression = "Parameters.Missing" };
        Assert.Contains("Missing", ParameterDependencies.Check([parameter]));
        Assert.Null(ParameterDependencies.Check([parameter], overrides: new Dictionary<string, object?> { ["Limit"] = 4 }));
    }

    [Fact]
    public void Prompt_MultipleParent_KeepsOnlyAllowedChildren()
    {
        var parent = new DesignerParameter("State", DesignerFieldType.Text, "A\nB")
        {
            AllowMultiple = true, AvailableValuesText = "A\nB"
        };
        var child = new DesignerParameter("City", DesignerFieldType.Text, "West\nEast")
        {
            AllowMultiple = true, AvailableValuesDataSet = "Cities",
            AvailableValuesValueField = "Name", AvailableValuesFilterField = "State", AvailableValuesDependsOn = "State"
        };
        IReadOnlyDictionary<string, string?>? confirmed = null;
        var prompt = Render<ParameterPromptDialog>(p => p.Add(c => c.Visible, true)
            .Add(c => c.Parameters, new[] { child, parent })
            .Add(c => c.OnConfirmed, result => { confirmed = result.Values; })
            .Add(c => c.ResolveOptions, (_, values) => Task.FromResult<IReadOnlyList<ParameterValue>>(
                values["State"] == "B" ? [new("East")] : [new("East"), new("West")])));
        prompt.Find("select[id$='-State']").Change(new[] { "B" });
        prompt.Find(".dlg-foot .primary").Click();
        Assert.Equal("East", confirmed!["City"]);
        Assert.Equal("B", confirmed["State"]);
    }
}
