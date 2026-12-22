namespace Reporting.Layout;

/// <summary>Independent budgets for portable documents. Expanded sizes refer to UTF-8 bytes.</summary>
public sealed record RepDocLimits
{
    /// <summary>Maximum size of the complete ZIP in bytes.</summary>
    public int MaxBytes { get; init; } = RenderedReportFile.DefaultMaxBytes;
    /// <summary>Maximum page count and maximum selection length, including repetitions.</summary>
    public int MaxPages { get; init; } = 10_000;
    /// <summary>Maximum uncompressed bytes in any one page.</summary>
    public int MaxPageBytes { get; init; } = 8 * 1024 * 1024;
    /// <summary>Combined uncompressed budget for manifest, index and navigation.</summary>
    public int MaxMetadataBytes { get; init; } = 4 * 1024 * 1024;
    /// <summary>Maximum uncompressed bytes across all entries.</summary>
    public int MaxExpandedBytes { get; init; } = 256 * 1024 * 1024;
    /// <summary>Maximum expanded bytes plus the logical charge for reconstructed rectangles when loading all pages.</summary>
    public int MaxMaterializedBytes { get; init; } = RenderedReportFile.DefaultMaxBytes;

    /// <summary>Maximum number of rectangles in one encoded run, including its first rectangle.</summary>
    public int MaxRectanglesPerBatch { get; init; } = 4096;

    /// <summary>Maximum drawing operations per page after expanding all runs.</summary>
    public int MaxPrimitivesPerPage { get; init; } = 65_536;

    /// <summary>Logical budget per open selection for verified page content. Zero disables reuse.</summary>
    public int MaxPageCacheBytes { get; init; } = 1024 * 1024;

    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegative(MaxPageCacheBytes);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxRectanglesPerBatch, 2);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxPrimitivesPerPage);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxPages);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(MaxPages, 65_531);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxPageBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxMetadataBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxExpandedBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxMaterializedBytes);
    }
}
