using Reporting.Layout;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private ReportDefinition? _schema;
    private DocumentTab? _creatingFrom;

    private async Task OnNewTab()
    {
        if (!await FlushCodeAsync()) return;
        _creatingFrom = State.ActiveTab;
        _schema = State.BuildDefinition();
    }

    private void CancelCreation()
    {
        _schema = null;
        _creatingFrom = null;
    }

    private async Task CreateDocumentAsync(ReportDefinition definition)
    {
        if (_creatingFrom != State.ActiveTab || !await LeaveDocumentAsync() || _creatingFrom != State.ActiveTab) return;
        var data = State.PreviewDataRegistry;
        var values = new Dictionary<string, string?>(_paramValues);
        CancelCreation();
        var tab = State.OpenNewDocument(definition.Name);
        State.LoadDefinition(definition);
        tab.PreviewDataRegistry = data;
        foreach (var parameter in definition.Parameters)
        {
            if (values.TryGetValue(parameter.Name, out var value)) tab.ParameterValues[parameter.Name] = value;
        }
        tab.IsDirty = true;
    }

    private Task<PreparedReport> PrepareDraftAsync(ReportDefinition report, CancellationToken token) =>
        PrepareDefinitionAsync(report, null, token);
}
