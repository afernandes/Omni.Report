using System.Collections.ObjectModel;
using Bunit;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Forms;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

/// <summary>Small defects seen in the browser (ROADMAP item 22): an encoded entity in a placeholder, a tab that kept
/// "Untitled.repx", an English type name under Portuguese labels, and allowed values offered for dates.</summary>
public sealed class SmallVisualDefectsTests : BunitContext
{
    public SmallVisualDefectsTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Fact]
    public void ParametersList_AllowedValuesPlaceholder_ContainsLineBreak()
    {
        var list = Render<ParametersList>(p => p.Add(x => x.Parameters,
            new ObservableCollection<DesignerParameter> { new("Status", DesignerFieldType.Text) }));

        list.Find("textarea").GetAttribute("placeholder").Should().Be("1|Active\n0|Inactive");
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("pt-BR")]
    public void ParametersList_WithoutLocalizationRegistration_ShowsEnglishTypes(string cultureName)
    {
        using var culture = new TestCulture(cultureName);
        var list = Render<ParametersList>(p => p.Add(x => x.Parameters,
            new ObservableCollection<DesignerParameter> { new("Inicio", DesignerFieldType.Date) }));

        list.FindAll("option").Select(o => o.TextContent).Should().Equal("Text", "Number", "Date", "Yes/No", "Currency");
    }

    [Fact]
    public void ParametersList_DateParameter_HidesAllowedValues()
    {
        var list = Render<ParametersList>(p => p.Add(x => x.Parameters,
            new ObservableCollection<DesignerParameter> { new("Inicio", DesignerFieldType.Date) }));

        list.Markup.Should().NotContain("Allowed values");
        list.FindAll("textarea").Should().BeEmpty();
    }

    [Fact]
    public void ParametersList_TextChangedToDate_PreservesEditableValues()
    {
        var parameter = new DesignerParameter("Status", DesignerFieldType.Text) { AvailableValuesText = "1|Ativo" };
        var list = Render<ParametersList>(p => p.Add(x => x.Parameters,
            new ObservableCollection<DesignerParameter> { parameter }));

        list.Find("select").Change(nameof(DesignerFieldType.Date));

        parameter.Type.Should().Be(DesignerFieldType.Date);
        list.Find("textarea").GetAttribute("value").Should().Be("1|Ativo",
            "values the prompt still uses must stay visible so they can be cleared");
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

        state.ActiveTab.FileName.Should().Be("Vendas por Cliente.repx");
    }

    [Fact]
    public void OpenFile_Repx_UsesOriginalFileName()
    {
        var state = new DesignerState();
        var bytes = new DesignerState().Save();
        var designer = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));

        designer.FindAll("button").First(b => b.TextContent.Trim() == "File").Click();
        designer.FindComponents<InputFile>()
            .First(c => (c.Instance.AdditionalAttributes?["accept"] as string)?.Split(',').Contains(".repx") == true)
            .UploadFiles(InputFileContent.CreateFromBinary(bytes, "folha-mensal.repx"));

        designer.WaitForAssertion(() => state.ActiveTab.FileName.Should().Be("folha-mensal.repx"), TimeSpan.FromSeconds(5));
    }
}
