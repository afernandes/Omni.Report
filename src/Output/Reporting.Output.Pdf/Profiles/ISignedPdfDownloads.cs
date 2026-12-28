using Reporting.Layout;

namespace Reporting.Output.Pdf;

/// <summary>Optional host capability. Each operation binds the original document size before slicing.</summary>
public interface ISignedPdfDownloads
{
    bool Supports(PdfProfile profile);
    ISignedPdfExporter Create(PdfProfile profile, int pageCount, PageRange? selection = null);
}
