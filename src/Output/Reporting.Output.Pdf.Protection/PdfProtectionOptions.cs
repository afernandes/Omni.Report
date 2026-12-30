namespace Reporting.Output.Pdf.Protection;

public sealed record PdfProtectionOptions
{
    public PdfPermissions Defaults { get; init; } = new();
    public int MaxDocumentBytes { get; init; } = 32 * 1024 * 1024;
    public int MaxConcurrentJobs { get; init; } = 2;

    /// <summary>Customize default reader permissions without mutating an existing host registration.</summary>
    public PdfProtectionOptions WithDefaults(Action<PdfPermissionsBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var permissions = new PdfPermissionsBuilder();
        configure(permissions);
        return this with { Defaults = permissions.Build(Defaults) };
    }

    internal void Validate()
    {
        ArgumentNullException.ThrowIfNull(Defaults);
        if (!Enum.IsDefined(Defaults.Printing)) throw new ArgumentOutOfRangeException(nameof(Defaults));
        if (MaxDocumentBytes is < 1 or > 256 * 1024 * 1024)
            throw new ArgumentOutOfRangeException(nameof(MaxDocumentBytes));
        if (MaxConcurrentJobs is < 1 or > 64)
            throw new ArgumentOutOfRangeException(nameof(MaxConcurrentJobs));
    }
}
