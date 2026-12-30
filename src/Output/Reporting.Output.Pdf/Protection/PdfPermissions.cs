namespace Reporting.Output.Pdf;

/// <summary>Effective permissions requested from conforming readers. Defaults are restrictive.</summary>
public sealed record PdfPermissions
{
    public PdfPrintingPermission Printing { get; init; }
    public bool AllowCopy { get; init; }
    public bool AllowModify { get; init; }
    public bool AllowAnnotations { get; init; }
    public bool AllowFormFilling { get; init; }
    public bool AllowAssembly { get; init; }
}
