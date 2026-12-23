using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.PropertyEditing;
using Reporting.Designer.Blazor.PropertyEditing.Sections;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.ComponentEditing;

public partial class ComponentEditorDialog
{
    [Parameter, EditorRequired] public ComponentEditSession Session { get; set; } = default!;
    [Parameter, EditorRequired] public DesignerState State { get; set; } = default!;
    [Parameter] public bool Visible { get; set; }
    [Parameter] public string? DataSet { get; set; }
    [Parameter] public string? Master { get; set; }
    [Parameter] public EventCallback<string?> EditExpression { get; set; }
    [Parameter] public EventCallback<int> EditMeasure { get; set; }
    [Parameter] public EventCallback OnClose { get; set; }

    [Parameter] public Func<int, CancellationToken, Task<Layout.ExpressionTestResult>>? TestBarcode { get; set; }

    private string? _error;
    private ElementViewModel Draft => Session.Draft;
    private string Title => T("Edit {0}", T(Draft.Kind switch
    {
        DesignerElementKind.Tablix => Draft.TablixIsMatrix ? "Matrix" : "Table",
        DesignerElementKind.QrCode => "QR Code",
        _ => Draft.KindLabel
    }));

    protected override void OnInitialized() => Draft.Changed += StateHasChanged;
    public void Dispose() => Draft.Changed -= StateHasChanged;

    private PropertySectionContext CreateContext()
    {
        var model = Draft.ToElement();
        var options = PropertyOptionContext.ForElement(model, State.DataSources, DataSet,
            State.Report.FindBand(DesignerBandKind.Detail)?.DataSetName ?? Master, State.Relations);
        return new(Draft, model, options, Master, State.Relations, EditExpression, EditMeasure) { TestBarcode = TestBarcode };
    }

    private async Task Apply()
    {
        _error = Session.Commit(State.ActiveTab);
        if (_error is null) await OnClose.InvokeAsync();
    }
}
