namespace Reporting.Output.Pdf;

/// <summary>Immutable, per-operation profile selection for PDF tools.</summary>
public interface IProfiledPdfExporter : IPageReportExporter
{
    PdfProfile Profile { get; }
    bool AllowProfileSelection { get; }
    IProfiledPdfExporter WithProfile(PdfProfile profile);
}
