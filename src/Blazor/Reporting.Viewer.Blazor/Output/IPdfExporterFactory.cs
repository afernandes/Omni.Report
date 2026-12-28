using Reporting.Output;
using Reporting.Output.Pdf;

namespace Reporting.Viewer.Blazor;

/// <summary>Creates a PDF exporter for downloads and browser printing.</summary>
public interface IPdfExporterFactory
{
    PdfProfile Profile => PdfProfile.Standard;
    bool AllowProfileSelection => false;
    bool AllowBrowserPrinting => true;

    IReportExporter CreatePrintPdf(string? title) => CreatePdf(title);

    /// <summary>Creates an exporter for one operation with the supplied document title.</summary>
    IReportExporter CreatePdf(string? title);
}
