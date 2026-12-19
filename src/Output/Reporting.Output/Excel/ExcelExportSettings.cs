namespace Reporting.Output;

/// <summary>Per-download options shared by the Viewer and Designer.</summary>
public sealed record ExcelExportSettings(bool SheetPerPage, bool FreezeHeader, bool AutoFilter)
{
    /// <summary>Original one-based number of the first selected page.</summary>
    public int FirstPage { get; init; } = 1;
}
