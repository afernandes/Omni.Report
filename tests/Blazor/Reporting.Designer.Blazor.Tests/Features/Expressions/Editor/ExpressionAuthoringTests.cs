using Bunit;
using Microsoft.JSInterop;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.DataSources;
using Reporting.Expressions;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ExpressionAuthoringTests : BunitContext
{
    [Fact]
    public void Validate_MalformedSecondPlaceholder_ReportsItsPositionWithoutCallingHostCode()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        int calls = 0;
        var registry = new ExpressionFunctionRegistry().Register("Tick", () => ++calls);
        var dialog = Render<ExpressionEditorDialog>(p => p.Add(x => x.Visible, true)
            .Add(x => x.InitialExpression, "{Code.Tick()} and {1 + }").Add(x => x.Functions, registry));
        dialog.FindAll("button").Single(b => b.TextContent == "Validate").Click();
        Assert.Contains("Invalid expression at position 20: 1 +", dialog.Markup);
        Assert.Equal(0, calls);
    }

    [Theory]
    [InlineData("Total {1", "Unmatched opening brace at position 7.")]
    [InlineData("Total }", "Unmatched closing brace at position 7.")]
    public void Validate_UnmatchedBrace_IdentifiesItsPosition(string text, string expected)
    {
        Assert.Equal(expected, ExpressionValidator.Validate(text, [], []));
    }

    [Fact]
    public void Validate_QuotedFieldAndEscapedBraces_UsesOnlyActualReferences()
    {
        var sources = new[] { new DesignerDataSource("Sales", []) };
        Assert.Null(ExpressionValidator.Validate("{{id}} {Concat('Fields.Missing', ':')}", sources, []));
        Assert.NotNull(ExpressionValidator.Validate("{1} {Fields.Amount + }", sources, []));
        Assert.Contains("Length", ExpressionValidator.Validate("{Length('Omni')}", sources, []));
        Assert.Null(ExpressionValidator.Validate("{Len('Omni')}", sources, []));
    }

    [Fact]
    public void Validate_FunctionWithFormattedField_ChecksTheWholeCallWithoutExecution()
    {
        var sources = new[] { new DesignerDataSource("Sales", [new DesignerField("Price", DesignerFieldType.Money)]) };
        static string DeliveryLabel(decimal price) => throw new InvalidOperationException("Validation must not execute report code.");
        var registry = new ExpressionFunctionRegistry().Register("DeliveryLabel", DeliveryLabel);

        Assert.Null(ExpressionValidator.Validate("Code.DeliveryLabel({Fields.Price:C})", sources, [], Format, functions: registry));
        Assert.Contains("Invalid arguments", ExpressionValidator.Validate("Code.DeliveryLabel({Fields.Price:C}, 0)", sources, [], Format, functions: registry));
        Assert.Contains("Fields.Missing", ExpressionValidator.Validate("Code.DeliveryLabel({Fields.Missing:C})", sources, [], Format, functions: registry));

        static string Format(string message, object?[] args) => string.Format(System.Globalization.CultureInfo.InvariantCulture, message, args);
    }

    [Fact]
    public void Validate_AllCatalogExamples_AcceptsEverySuggestion()
    {
        var sources = new[] { new DesignerDataSource("Sales", [new DesignerField("Total", DesignerFieldType.Money)]) };
        foreach (var entry in ExpressionFunctionCatalog.BuiltIns)
        {
            Assert.Null(ExpressionValidator.Validate("{" + entry.Example + "}", sources, []));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Test_MissingOrEmptyLiveSource_DistinguishesSimulationFromNoRows(bool live)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var state = new DesignerState();
        state.DataSources.Clear();
        state.DataSources.Add(new DesignerDataSource("Sales", [new DesignerField("Amount", DesignerFieldType.Money)]));
        state.Report.FindBand(DesignerBandKind.Detail)!.DataSetName = "Sales";
        var box = new ElementViewModel(DesignerElementKind.TextBox, "amount") { Expression = "{Fields.Amount:N2}" };
        state.Report.FindBand(DesignerBandKind.Detail)!.AddElement(box);
        state.SelectedElement = box;
        if (live)
        {
            state.PreviewDataRegistry = new DataSourceRegistry();
            state.PreviewDataRegistry.Register(new DataTableDataSource("Sales", new System.Data.DataTable()));
        }
        var designer = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));
        designer.Find("button[title='Expression editor (F8)']").Click();
        var dialog = designer.FindComponent<ExpressionEditorDialog>();
        dialog.FindAll("button").Single(b => b.TextContent.Contains("▶ Test")).Click();
        await dialog.WaitForAssertionAsync(() =>
        {
            Assert.Contains(live ? "Report data" : "Simulated data", dialog.Markup);
            Assert.Contains(live ? "No matching records." : "1.234,56", dialog.Markup);
        }, TimeSpan.FromSeconds(10));
    }
}
