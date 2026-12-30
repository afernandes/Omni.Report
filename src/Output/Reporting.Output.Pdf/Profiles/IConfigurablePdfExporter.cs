namespace Reporting.Output.Pdf;

/// <summary>Optional capability for PDF exporters that can create a per-file snapshot.</summary>
public interface IConfigurablePdfExporter : IProfiledPdfExporter
{
    IConfigurablePdfExporter WithOptions(PdfOperationBuilder operation);
}
