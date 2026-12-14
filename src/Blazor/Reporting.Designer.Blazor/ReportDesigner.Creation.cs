using Reporting.Layout;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private async Task CreateDocumentAsync(ReportDefinition definition)
    {
        try { await _documents.CreateAsync(definition); }
        catch (Exception error) { _alert = new("Could not open the file", error.Message); }
    }

    private Task<PreparedReport> PrepareDraftAsync(ReportDefinition report, CancellationToken token) =>
        PrepareDefinitionAsync(report, null, token);
}
