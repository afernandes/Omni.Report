using Reporting.Output;
using Reporting.Output.Pdf;

namespace Reporting.Viewer.Blazor;

/// <summary>Requested PDF profile and per-download overrides before rendering and signing.</summary>
public sealed class PdfExportingEventArgs : ReportExportingEventArgs
{
    internal PdfExportingEventArgs(string documentName, string fileName, int pageCount, PageRange? selection,
        PdfProfile profile, bool signed, CancellationToken token)
        : base(documentName, "pdf", fileName, pageCount, selection, token)
    {
        Profile = profile;
        IsSigned = signed;
    }

    public PdfProfile Profile { get; }
    public bool IsSigned { get; }
    public PdfOperationBuilder Options { get; } = new();
}
