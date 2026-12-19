using Reporting.Layout.Tabular;
using Reporting.Output;

namespace Reporting.Viewer.Blazor;

/// <summary>One confirmed workbook download. Analysis and physical page ranges are mutually exclusive.</summary>
public sealed record ExcelExportJob(IExcelExporter Exporter, PageRange? Range, AnalysisSource? Analysis,
    CancellationToken CancellationToken, string TransferId);
