namespace Reporting.Output.Pdf.Protection;

public static class PdfProtectionExtensions
{
    /// <summary>Keep the original rendering settings and bind an explicit server policy for this scope.</summary>
    public static ProtectedPdfExporter WithProtection(this SkiaPdfExporter exporter,
        PdfProtectionProvider provider, IPdfProtectionPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(exporter);
        return new ProtectedPdfExporter(provider, policy, exporter.Options);
    }
}
