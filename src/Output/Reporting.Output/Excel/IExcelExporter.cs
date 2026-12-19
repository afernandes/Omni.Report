namespace Reporting.Output;

/// <summary>Optional workbook settings supported by an Excel exporter registered by the host.</summary>
public interface IExcelExporter : IReportExporter, IAnalysisExporter
{
    /// <summary>Initial settings for a new export.</summary>
    ExcelExportSettings Defaults { get; }

    /// <summary>Creates an isolated exporter without changing host limits, warnings or other requests.</summary>
    IExcelExporter Configure(ExcelExportSettings settings, Action<long> onProgress);
}
