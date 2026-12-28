namespace Reporting.Output.Pdf.Signing;

public sealed record PdfSigningOptions
{
    public PdfExportOptions Pdf { get; init; } = PdfExportOptions.Default;
    public int MaxDocumentBytes { get; init; } = 32 * 1024 * 1024;
    public int SignatureCapacity { get; init; } = 16384;

    internal int Limit => (int)Math.Min(MaxDocumentBytes, Pdf.MaxValidationBytes);

    internal void Validate()
    {
        ArgumentNullException.ThrowIfNull(Pdf);
        Pdf.Validate();
        if (Pdf.Profile == PdfProfile.PdfA2b && Pdf.ArchiveValidator is null)
            throw new InvalidOperationException("Signing an archive requires a final PDF/A-2b validator.");
        if (SignatureCapacity is < 2048 or > 65536)
            throw new ArgumentOutOfRangeException(nameof(SignatureCapacity));
        if (Limit <= 2 * SignatureCapacity || MaxDocumentBytes > 256 * 1024 * 1024)
            throw new ArgumentOutOfRangeException(nameof(MaxDocumentBytes));
    }
}
