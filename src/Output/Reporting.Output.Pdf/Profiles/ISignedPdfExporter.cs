namespace Reporting.Output.Pdf;

/// <summary>Explicit download only. Never use as a default or print exporter.</summary>
public interface ISignedPdfExporter : IProfiledPdfExporter
{
    string FailureMessage(Exception error);
}
