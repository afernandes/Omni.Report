using Reporting.Output;

namespace Reporting.Viewer.Blazor;

/// <summary>Creates a PDF exporter for downloads and browser printing.</summary>
public interface IPdfExporterFactory
{
    /// <summary>Creates an exporter for one operation with the supplied document title.</summary>
    IReportExporter CreatePdf(string? title);
}
