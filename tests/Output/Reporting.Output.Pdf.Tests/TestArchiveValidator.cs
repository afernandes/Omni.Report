using Xunit;

namespace Reporting.Output.Pdf.Tests;

internal sealed class TestArchiveValidator(bool accepted, CancellationTokenSource? source = null) : IPdfArchiveValidator
{
    public Stream? Document { get; private set; }
    public long Length { get; private set; }

    public bool Validate(Stream document, PdfProfile profile, CancellationToken cancellationToken)
    {
        Document = document;
        Length = document.Length;
        Assert.Equal(PdfProfile.PdfA2b, profile);
        Assert.False(document.CanWrite);
        Assert.Equal(0, document.Position);
        Assert.Equal((int)'%', document.ReadByte());
        source?.Cancel();
        return accepted;
    }
}
