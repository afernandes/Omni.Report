using Bunit;
using Reporting.CodeFirst;
using Reporting.Designer.Blazor.Features.Tablix.Data;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Layout;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class MatrixEditorTests : BunitContext
{
    [Fact]
    public async Task Preview_SlowSource_ReadsOnlyOnRequestAndCancelsWithoutEditing()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var definition = ReportBuilder.Create("Sales")
            .Detail(d => d.Height(10).Tablix(t => t.DataSet("Sales")
                .RowGroup("Fields.Category").ColumnGroup("Fields.Month")
                .Measure("Revenue", "Fields.Amount")).At(0, 0).Size(180, 10))
            .Build().Definition;
        var owner = ElementViewModel.FromElement(Assert.Single(definition.Detail.Elements));
        var state = new DesignerState { SelectedElement = owner };
        var original = owner.ToElement();
        var pending = new TaskCompletionSource<RenderedReport>(TaskCreationOptions.RunContinuationsAsynchronously);
        int reads = 0;
        CancellationToken token = default;

        Task<RenderedReport> Preview(TablixElement table, int master, CancellationToken cancellation)
        {
            reads++;
            token = cancellation;
            return pending.Task.WaitAsync(cancellation);
        }

        var editor = Render<MatrixEditor>(p => p.Add(c => c.Owner, owner)
            .Add(c => c.State, state).Add(c => c.Preview, Preview));
        editor.Find(".measure input").Change("Sales total");
        Assert.Equal(0, reads);
        var run = editor.Find(".matrix-preview").ClickAsync(new());
        editor.WaitForAssertion(() => Assert.Equal(1, reads));
        editor.FindAll("button").Single(button => button.TextContent == "Cancel preview").Click();
        await run.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(token.IsCancellationRequested);
        Assert.Equal(original, owner.ToElement());
        Assert.Empty(editor.FindAll(".matrix-sample, .matrix-error"));
    }
}
