using System.Collections.ObjectModel;
using Bunit;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Forms;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

/// <summary>Small defects seen in the browser (ROADMAP item 22): a tab that kept
/// "Untitled.repx", an English type name under Portuguese labels, and allowed values offered for dates.</summary>
public sealed class SmallVisualDefectsTests : BunitContext
{
    public SmallVisualDefectsTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Theory]
    [InlineData("en-US")]
    [InlineData("pt-BR")]
    public void ParametersList_WithoutLocalizationRegistration_ShowsEnglishTypes(string cultureName)
    {
        using var culture = new TestCulture(cultureName);
        var list = Render<ParametersList>(p => p.Add(x => x.Parameters,
            new ObservableCollection<DesignerParameter> { new("Inicio", DesignerFieldType.Date) }));

        list.Find(".parameter-edit small").TextContent.Should().Be("Date");
    }

    [Fact]
    public async Task Edit_DateWithoutChoices_HidesAvailableValuesTab()
    {
        var parameter = new DesignerParameter("Start", DesignerFieldType.Date);
        var editor = Render<ParameterEditorDialog>(p => p.Add(x => x.Parameters,
            new ObservableCollection<DesignerParameter> { parameter }));
        await editor.InvokeAsync(() => editor.Instance.Edit(parameter));

        editor.FindAll(".parameter-editor nav button").Should().HaveCount(2);
        editor.Find(".parameter-editor nav button:last-child").Click();
        editor.Find(".default-mode").Change("Literal");
        editor.Find(".literal").GetAttribute("type").Should().Be("date");
    }

    [Fact]
    public async Task Edit_TextChangedToDate_PreservesEditableValues()
    {
        var parameter = new DesignerParameter("Status", DesignerFieldType.Text) { AvailableValuesText = "1|Ativo" };
        var list = Render<ParameterEditorDialog>(p => p.Add(x => x.Parameters,
            new ObservableCollection<DesignerParameter> { parameter }));
        await list.InvokeAsync(() => list.Instance.Edit(parameter));

        list.Find("select").Change(nameof(DesignerFieldType.Date));

        parameter.Type.Should().Be(DesignerFieldType.Text);
        list.Find(".parameter-editor nav button:last-child").Click();
        list.Find(".choice input").GetAttribute("value").Should().Be("1");
        list.Find(".choice input:last-of-type").GetAttribute("value").Should().Be("Ativo");
    }

    [Fact]
    public void ParameterPrompt_DateParameter_ShowsEnglishType()
    {
        var prompt = Render<ParameterPromptDialog>(p => p
            .Add(x => x.Visible, true)
            .Add(x => x.Parameters, [new DesignerParameter("Inicio", DesignerFieldType.Date)]));

        prompt.Find(".pp-type").TextContent.Should().Be("Date");
    }

    [Fact]
    public void LoadDefinition_NamedReport_UsesAuthoredTitle()
    {
        var state = new DesignerState();
        var definition = new DesignerState(new ReportDefinitionViewModel("Vendas por Cliente")).BuildDefinition();

        state.LoadDefinition(definition);

        state.ActiveTab.FileName.Should().Be("Vendas por Cliente.omnireport");
    }

    [Fact]
    public void OpenFile_Repx_UsesOriginalFileName()
    {
        var state = new DesignerState();
        var bytes = Reporting.Serialization.ReportSerializerExtensions.SaveToBytes(
            new Reporting.Serialization.RepxSerializer(), new DesignerState().BuildDefinition());
        var designer = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));

        designer.FindAll("button").First(b => b.TextContent.Trim() == "File").Click();
        designer.FindComponents<InputFile>()
            .First(c => (c.Instance.AdditionalAttributes?["accept"] as string)?.Split(',').Contains(".repx") == true)
            .UploadFiles(InputFileContent.CreateFromBinary(bytes, "folha-mensal.repx"));

        designer.WaitForAssertion(() => state.ActiveTab.FileName.Should().Be("folha-mensal.repx"), TimeSpan.FromSeconds(5));
    }
}
