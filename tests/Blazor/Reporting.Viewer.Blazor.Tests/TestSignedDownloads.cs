using Reporting.Output;
using Reporting.Output.Pdf;

namespace Reporting.Viewer.Blazor.Tests;

internal sealed class TestSignedDownloads : ISignedPdfDownloads
{
    public int Requests { get; private set; }

    public bool Supports(PdfProfile profile) => profile == PdfProfile.Standard;

    public ISignedPdfExporter Create(PdfProfile profile, int pageCount, PageRange? selection = null)
    {
        Requests++;
        throw new InvalidOperationException("No signature was requested.");
    }
}
