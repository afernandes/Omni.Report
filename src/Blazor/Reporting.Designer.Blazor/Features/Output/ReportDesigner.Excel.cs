using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Viewer.Blazor;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.Features.Output;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    /// <summary>Offers a host-approved, deferred data query for this exact preview and parameter snapshot.</summary>
    [Parameter] public Func<ReportDefinition, IReadOnlyDictionary<string, object?>, ExcelAnalysis?>? ResolveExcelAnalysis { get; set; }

    private IExcelExporter? _excelExporter;
    private PreparedReport? _excelDocument;
    private PreparedReport? _analysisDocument;
    private ExcelAnalysis? _excelAnalysis;

    private void ResetExcel()
    {
        CloseExcel();
        _analysisDocument = null;
        _excelAnalysis = null;
    }

    private void CloseExcel()
    {
        _excelExporter = null;
        _excelDocument = null;
    }

    private Task ExportWorkbookAsync(ExcelExportJob job) =>
        _output.WithDocumentAsync(false, async (document, lifetime) =>
        {
            if (!ReferenceEquals(document, _excelDocument)) return;
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(lifetime, job.CancellationToken);
            var token = cancellation.Token;
            try
            {
                var operation = await ReportExportPreparation.PrepareAsync(job.Exporter, document.Name,
                    OutputFileName.Sanitize(document.Name) + job.Exporter.FileExtension, document.PageCount,
                    job.Range, OnExporting, OnPdfExporting, token);
                if (operation is null || !ReferenceEquals(document, _preview.Document)) return;
                using var output = ViewerOutputStorage.Create();
                if (job.Analysis is { } source)
                {
                    await job.Exporter.ExportAnalysisAsync(source, output, token);
                }
                else
                {
                    await job.Exporter.ExportAsync(document, output, job.Range, token);
                }
                token.ThrowIfCancellationRequested();
                if (!ReferenceEquals(document, _preview.Document)) return;
                output.Position = 0;
                using var stream = new DotNetStreamReference(output, leaveOpen: true);
                await Js.InvokeVoidAsync("omniViewer.download", token,
                    operation.FileName, job.Exporter.ContentType, stream, job.TransferId);
            }
            catch (Exception) when (token.IsCancellationRequested) { }
            catch (Exception error)
            {
                DesignerLog.ExportFailed(Logger, job.Exporter.Format, error);
                _alert = new("Export failed", T("Could not export the workbook. Check access and try again."));
            }
        });
}
