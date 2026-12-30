namespace Reporting.Output.Pdf;

public sealed class PdfPermissionsBuilder
{
    private readonly List<Func<PdfPermissions, PdfPermissions>> _changes = [];

    public PdfPermissionsBuilder Printing(PdfPrintingPermission permission)
    {
        if (!Enum.IsDefined(permission)) throw new ArgumentOutOfRangeException(nameof(permission));
        return Set(current => current with { Printing = permission });
    }

    public PdfPermissionsBuilder AllowCopy(bool enabled) =>
        Set(current => current with { AllowCopy = enabled });

    public PdfPermissionsBuilder AllowModify(bool enabled) =>
        Set(current => current with { AllowModify = enabled });

    public PdfPermissionsBuilder AllowAnnotations(bool enabled) =>
        Set(current => current with { AllowAnnotations = enabled });

    public PdfPermissionsBuilder AllowFormFilling(bool enabled) =>
        Set(current => current with { AllowFormFilling = enabled });

    public PdfPermissionsBuilder AllowAssembly(bool enabled) =>
        Set(current => current with { AllowAssembly = enabled });

    private PdfPermissionsBuilder Set(Func<PdfPermissions, PdfPermissions> change)
    {
        _changes.Add(change);
        return this;
    }

    public PdfPermissions Build(PdfPermissions? defaults = null) =>
        _changes.Aggregate(defaults ?? new PdfPermissions(), (current, change) => change(current));
}
