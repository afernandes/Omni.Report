namespace Reporting.Paper;

/// <summary>Placement on the oriented sheet.</summary>
public enum PageFormArea
{
    /// <summary>Entire sheet.</summary>
    Page,
    /// <summary>Inside page margins.</summary>
    Content,
    /// <summary>Explicit physical coordinates.</summary>
    Manual
}
