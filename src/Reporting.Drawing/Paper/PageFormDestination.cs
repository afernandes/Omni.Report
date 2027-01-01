namespace Reporting.Paper;

/// <summary>Operations that include artwork.</summary>
[Flags]
public enum PageFormDestination
{
    /// <summary>Keep only in the editable definition.</summary>
    DesignOnly = 0,
    /// <summary>Display on screen.</summary>
    Preview = 1,
    /// <summary>Include in graphical exports.</summary>
    Export = 2,
    /// <summary>Include in graphical printing.</summary>
    Print = 4,
    /// <summary>Preview and export on preprinted stock.</summary>
    Digital = Preview | Export,
    /// <summary>Include in every graphical operation.</summary>
    All = Digital | Print
}
