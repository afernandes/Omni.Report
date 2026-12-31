using Microsoft.AspNetCore.Components;
using Reporting.Layout;
using Reporting.Designer.Blazor.Features.Creation;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    /// <summary>Allows adding a source to the new report draft. The host controls access to data providers.</summary>
    [Parameter] public bool AllowWizardDataSourceCreation { get; set; } = true;

    /// <summary>Controls sampling and whether users can run all rows or finish without a preview.</summary>
    [Parameter] public WizardPreviewPolicy WizardPreview { get; set; } = new();

    private async Task CreateDocumentAsync(ReportDefinition definition)
    {
        try { await _documents.CreateAsync(definition); }
        catch (Exception error) { _alert = new("Could not open the file", error.Message); }
    }

    private Task<PreparedReport> PrepareDraftAsync(WizardPreviewRequest request, CancellationToken token) =>
        PrepareDefinitionAsync(request.Definition, request.Values, token, ContentLanguage,
            request.Definition.DataSources.Select(ViewModels.DesignerDataSource.FromDefinition), request);
}
