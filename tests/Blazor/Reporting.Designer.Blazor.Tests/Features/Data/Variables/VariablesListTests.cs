using Bunit;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Parameters;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class VariablesListTests : BunitContext
{
    [Fact]
    public async Task Edit_SecondVariable_UpdatesOnlyItsNameExpressionAndScope()
    {
        var first = new DesignerVariable("Total", "Sum(Fields.Total)");
        var second = new DesignerVariable("Amount");
        var view = Render<VariablesList>(p => p.Add(c => c.Variables, [first, second]));

        const string row = ".variable:last-child";
        Assert.Equal(new[] { "Report", "Row" }, view.FindAll($"{row} option").Select(o => o.GetAttribute("value")));
        await view.FindAll($"{row} input")[0].ChangeAsync("Gross");
        await view.FindAll($"{row} input")[1].ChangeAsync("Fields.Total");
        await view.Find($"{row} select").ChangeAsync("Row");

        Assert.Equal("Gross", second.Name);
        Assert.Equal("Fields.Total", second.Expression);
        Assert.Equal(VariableScope.Row, second.Scope);
        Assert.Equal("Total", first.Name);
        Assert.Equal("Sum(Fields.Total)", first.Expression);
        Assert.Equal(VariableScope.Report, first.Scope);
    }

    [Fact]
    public void Remove_FilteredList_ReportsTheDisplayedVariable()
    {
        var first = new DesignerVariable("Total");
        var second = new DesignerVariable("Gross");
        DesignerVariable? removed = null;
        var view = Render<VariablesList>(p => p
            .Add(c => c.Variables, [first, second])
            .Add(c => c.OnRemove, variable => { removed = variable; }));

        view.Render(p => p.Add(c => c.Variables, [second]));
        view.Find(".variable button").Click();

        Assert.Same(second, removed);
    }
}
