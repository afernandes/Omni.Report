namespace Reporting.Serialization;

/// <summary>Per-operation bounds set by the application, independent of any document metadata.</summary>
public sealed record ReportPackageLimits(
    int MaxEntries = 512,
    int MaxEntryBytes = 32 * 1024 * 1024,
    int MaxTotalBytes = 128 * 1024 * 1024,
    int MaxArchiveBytes = 128 * 1024 * 1024)
{
    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxEntries);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxEntryBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxTotalBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxArchiveBytes);
    }
}
