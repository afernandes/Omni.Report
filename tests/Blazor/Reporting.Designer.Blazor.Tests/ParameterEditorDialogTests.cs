using Bunit;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ParameterEditorDialogTests : BunitContext
{
    private readonly DesignerState _state = new();

    public ParameterEditorDialogTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _state.Parameters.Clear();
    }

    [Fact]
    public void Render_StandaloneAddCallback_ShowsOnlyWhenProvided()
    {
        var calls = 0;
        var list = Render<ParametersList>(p => p.Add(c => c.Parameters, _state.Parameters));
        Assert.Empty(list.FindAll(".parameter-add"));
        list.Render(p => p.Add(c => c.Parameters, _state.Parameters).Add(c => c.OnAdd, () => { calls++; }));
        list.Find(".parameter-add").Click();
        Assert.Equal(1, calls);
    }

    private IRenderedComponent<ParameterEditorDialog> Editor() =>
        Render<ParameterEditorDialog>(p => p.Add(x => x.Parameters, _state.Parameters)
            .AddCascadingValue(_state.History));

    [Fact]
    public async Task Create_DuplicateNameAndCancellation_LeavesCollectionAndHistoryUntouched()
    {
        _state.Parameters.Add(new("Param2", DesignerFieldType.Number));
        var editor = Editor();
        await editor.InvokeAsync(editor.Instance.Create);
        Assert.Equal("Param1", editor.Find(".parameter-name").GetAttribute("value"));
        editor.Find(".parameter-name").Input("param2");
        editor.Find(".parameter-apply").Click();
        Assert.NotNull(editor.Find("[role=alert]"));
        editor.Find(".dlg-foot button").Click();
        Assert.Single(_state.Parameters);
        Assert.False(_state.History.CanUndo);
    }

    [Theory]
    [InlineData(DesignerFieldType.Date, "2026-05-01")]
    [InlineData(DesignerFieldType.Number, "42")]
    [InlineData(DesignerFieldType.Money, "19.95")]
    [InlineData(DesignerFieldType.Text, "North")]
    [InlineData(DesignerFieldType.Bool, "False")]
    public async Task Apply_FixedDefault_RoundTripsAndUndoesAsOneChange(DesignerFieldType type, string value)
    {
        var editor = Editor();
        await editor.InvokeAsync(editor.Instance.Create);
        editor.Find(".parameter-type").Change(type.ToString());
        editor.Find(".parameter-editor nav button:nth-child(2)").Click();
        editor.Find(".default-mode").Change("Literal");
        editor.Find(".literal").Change(value);
        editor.Find(".parameter-apply").Click();

        var parameter = Assert.Single(_state.Parameters);
        Assert.Equal(value, parameter.DefaultValue);
        var reopened = new DesignerState();
        reopened.Load(_state.Save());
        Assert.Equal(value, Assert.Single(reopened.Parameters).DefaultValue);
        reopened.LoadRepJson(_state.SaveRepJson());
        Assert.Equal(value, Assert.Single(reopened.Parameters).DefaultValue);
        await editor.InvokeAsync(() => _state.History.Undo());
        Assert.Empty(_state.Parameters);
        await editor.InvokeAsync(() => _state.History.Redo());
        Assert.Same(parameter, Assert.Single(_state.Parameters));
    }

    [Fact]
    public async Task Edit_MixedSourcesAndDefaults_PreservesSettingsUntilConfirmed()
    {
        _state.Parameters.Add(new("State", DesignerFieldType.Text));
        var city = new DesignerParameter("City", DesignerFieldType.Text, "A")
        {
            AvailableValuesText = "A|All",
            AvailableValuesDataSet = "Cities",
            AvailableValuesValueField = "Id",
            AvailableValuesLabelField = "Name",
            AvailableValuesDependsOn = "State",
            AvailableValuesFilterField = "StateCode",
            DefaultValueExpression = "Parameters.State",
            AllowMultiple = true,
            Nullable = true,
            AllowBlank = true,
            Hidden = true
        };
        _state.Parameters.Add(city);
        var editor = Editor();
        await editor.InvokeAsync(() => editor.Instance.Edit(city));
        editor.Find(".parameter-prompt").Change("City name");
        Assert.Null(city.Prompt);
        editor.Find(".parameter-apply").Click();
        Assert.Equal("City name", _state.Parameters[1].Prompt);
        const string label = "City name";
        var actual = _state.Parameters[1].ToReportParameter();
        Assert.Equal(new[] { "A" }, Assert.IsType<string[]>(actual.DefaultValue));
        Assert.Equal(city.ToReportParameter() with { Prompt = label, DefaultValue = actual.DefaultValue }, actual);
        await editor.InvokeAsync(() => _state.History.Undo());
        Assert.Same(city, _state.Parameters[1]);
    }

    [Fact]
    public async Task Delete_ConfirmedParameter_RestoresOriginalPositionOnUndo()
    {
        var first = new DesignerParameter("First", DesignerFieldType.Text);
        _state.Parameters.Add(first);
        _state.Parameters.Add(new("Second", DesignerFieldType.Text));
        var editor = Editor();
        await editor.InvokeAsync(() => editor.Instance.Delete(first));
        Assert.Equal(2, _state.Parameters.Count);
        editor.Find(".parameter-apply").Click();
        Assert.Equal("Second", Assert.Single(_state.Parameters).Name);
        await editor.InvokeAsync(() => _state.History.Undo());
        Assert.Same(first, _state.Parameters[0]);
    }

    [Fact]
    public void Search_FiftyParameters_FindsPromptWithoutReordering()
    {
        for (var index = 1; index <= 50; index++)
            _state.Parameters.Add(new($"P{index}", DesignerFieldType.Text) { Prompt = $"Region {index}" });

        var panel = Render<LeftPanel>(p => p.Add(x => x.Parameters, _state.Parameters)
            .Add(x => x.DataSources, _state.DataSources));
        panel.FindAll(".panel-tab")[1].Click();
        Assert.Equal(50, panel.FindAll(".parameter-row").Count);
        panel.Find("input[type=search]").Input("region 49");
        Assert.Equal("P49", Assert.Single(panel.FindAll(".parameter-row strong")).TextContent);
        Assert.Equal("P1", _state.Parameters[0].Name);
    }

    [Fact]
    public async Task Apply_DefaultExpression_RejectsRowFieldsAndAcceptsEarlierParameters()
    {
        _state.Parameters.Add(new("Start", DesignerFieldType.Number));
        var editor = Editor();
        await editor.InvokeAsync(editor.Instance.Create);
        editor.Find(".parameter-type").Change("Number");
        editor.Find(".parameter-editor nav button:nth-child(2)").Click();
        editor.Find(".default-mode").Change("Expression");
        editor.Find(".formula input").Change("Fields.Total");
        editor.Find(".parameter-apply").Click();
        Assert.Single(_state.Parameters);
        Assert.Contains("Fields.Total", editor.Find("[role=alert]").TextContent);
        editor.Find(".formula input").Change("Parameters.Start + 1");
        editor.Find(".parameter-apply").Click();
        Assert.Equal("Parameters.Start + 1", _state.Parameters[1].DefaultValueExpression);
    }

    [Fact]
    public async Task Apply_AvailableValues_StoresSeparateValueAndLabel()
    {
        var editor = Editor();
        await editor.InvokeAsync(editor.Instance.Create);
        editor.Find(".parameter-editor nav button:last-child").Click();
        editor.Find(".add-choice").Click();
        editor.Find(".choice input").Change("A");
        editor.Find(".choice input:last-of-type").Change("Active");
        editor.Find(".parameter-apply").Click();

        var reopened = new DesignerState();
        reopened.Load(_state.Save());
        Assert.Equal("A|Active", Assert.Single(reopened.Parameters).AvailableValuesText);
    }
}
