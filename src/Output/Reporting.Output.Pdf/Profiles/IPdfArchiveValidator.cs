namespace Reporting.Output.Pdf;

/// <summary>A host-owned verifier. Read the final PDF from the borrowed stream and return true only on conformance.</summary>
public interface IPdfArchiveValidator
{
    bool Validate(Stream document, PdfProfile profile, CancellationToken cancellationToken);
}
