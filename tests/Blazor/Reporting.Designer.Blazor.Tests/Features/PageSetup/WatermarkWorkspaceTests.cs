using Bunit;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Common;
using Reporting.CodeFirst;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Serialization;
using Reporting.Paper;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class WatermarkWorkspaceTests : BunitContext
{
    private static DesignerState CreateState()
    {
        var state = new DesignerState();
        state.LoadDefinition(state.Report.Build() with
        {
            Watermarks = new WatermarkPolicy
            {
                Marks = EquatableArray.Create(new NamedWatermark("Invoice",
                    new PageWatermark { Text = new WatermarkText("Original") })),
                Rules = EquatableArray.Create(new WatermarkRule(WatermarkPages.First, "Invoice")),
                DefaultName = "Invoice"
            }
        });
        return state;
    }

    private IRenderedComponent<PageSetupDialog> Open(DesignerState state)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var dialog = Render<PageSetupDialog>(p => p.Add(c => c.Visible, true)
            .Add(c => c.State, state).Add(c => c.InitialPageSetup, state.Report.PageSetup));
        dialog.Find("[id$='-watermark-tab']").Click();
        return dialog;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Apply_InvoiceCopies_PreservesCodeFirstRulesAndPagesAfterReopening(bool isDraft)
    {
        var original = Sample26_WatermarkedInvoice.BuildCopies(isDraft);
        var state = new DesignerState();
        state.LoadDefinition(original.Definition);
        var dialog = Open(state);
        dialog.FindAll(".modes button")[1].Click();
        Assert.Equal(3, dialog.FindAll(".rule").Count);
        dialog.Find(".dlg-foot .primary").Click();

        var serializer = new OmniJsonSerializer();
        var reopened = serializer.LoadFromBytes(state.SaveOmniJson());
        Assert.Equal(original.Definition.Watermarks, reopened.Watermarks);
        var actual = await new Report(reopened, original.DataSources).PaginateAsync();
        Assert.Equal((await original.PaginateAsync()).Pages, actual.Pages);
    }

    [Fact]
    public void Apply_CodeFirstGroupWithoutBands_PreservesScopeAndUpdatesReferences()
    {
        var original = ReportBuilder.Create("Invoices")
            .Group("Store", "'Main'", _ => { })
            .Watermarks(m => m.Add("Invoice", new PageWatermark { Text = new WatermarkText("Copy") })
                .ForGroup("Store", "Invoice").Default("Invoice"))
            .Detail(d => d.Height(10))
            .Build().Definition;
        var state = new DesignerState();
        state.LoadDefinition(original);
        var dialog = Open(state);
        dialog.Find(".wm-name").Change("Changed");
        dialog.Find(".dlg-foot .primary").Click();
        var serializer = new OmniJsonSerializer();
        var reopened = serializer.LoadFromBytes(serializer.SaveToBytes(state.Report.Build()));
        Assert.Equal(original.Groups, reopened.Groups);
        Assert.Equal("Changed", reopened.Watermarks!.Groups["Store"]);
        Assert.Equal("Changed", reopened.Watermarks.DefaultName);
    }

    [Fact]
    public void Apply_InvalidRange_LeavesCommittedRuleUnchanged()
    {
        var state = CreateState();
        var dialog = Open(state);
        dialog.FindAll(".modes button")[1].Click();
        dialog.Find(".rule select").Change("Range");
        dialog.Find(".rule input[placeholder='1,3-5,8']").Change("9-3");
        dialog.Find(".dlg-foot .primary").Click();
        Assert.NotEmpty(dialog.FindAll("[role=alert]"));
        Assert.Equal(WatermarkPages.First, state.Report.Watermarks!.Rules[0].Pages);
    }

    [Fact]
    public void Apply_RenamedMarkAndRange_UndoesAndRedoesAsOneCommand()
    {
        var state = CreateState();
        var original = state.Report.Build();
        var dialog = Open(state);
        dialog.Find(".wm-name").Change("Copy");
        dialog.FindAll(".modes button")[1].Click();
        dialog.Find(".rule select").Change("Range");
        dialog.Find(".rule input[placeholder='1,3-5,8']").Change("3,1-2");
        dialog.Find(".dlg-foot .primary").Click();
        var policy = state.Report.Build().Watermarks!;
        Assert.Equal("Copy", policy.DefaultName);
        Assert.Equal("Copy", policy.Rules[0].Name);
        Assert.Equal("1-3", policy.Rules[0].Pages.Selection);
        Assert.True(state.History.Undo());
        Assert.Equal(original, state.Report.Build());
        Assert.True(state.History.Redo());
        Assert.Equal(policy, state.Report.Build().Watermarks);
    }

    [Fact]
    public void Cancel_EditedContent_PreservesOriginalDefinitionAndHistory()
    {
        var state = CreateState();
        var original = state.Report.Build();
        var revision = state.History.Revision;
        var dialog = Open(state);
        dialog.Find("fieldset input[type=text]").Change("Edited");
        dialog.FindAll(".modes button")[2].Click();
        Assert.Contains("Rule 1", dialog.Find(".wm [role=status]").TextContent);
        dialog.Find(".dlg-foot button").Click();
        Assert.Equal(original, state.Report.Build());
        Assert.Equal(revision, state.History.Revision);
    }

    [Theory]
    [InlineData("Fields.Amount")]
    [InlineData("Sum(1)")]
    public void Apply_UnavailableExpression_DoesNotCommit(string expression)
    {
        var state = CreateState();
        var dialog = Open(state);
        dialog.FindAll(".modes button")[1].Click();
        dialog.Find(".rule .line input").Change(expression);
        dialog.Find(".dlg-foot .primary").Click();
        Assert.NotEmpty(dialog.FindAll("[role=alert]"));
        Assert.Null(state.Report.Watermarks!.Rules[0].Condition);
    }
}
