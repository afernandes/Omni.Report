namespace Reporting.Paper;

/// <summary>Paper supplied for one print operation.</summary>
public enum PaperMode
{
    /// <summary>Honor the document print flag.</summary>
    UseDocumentSettings,
    /// <summary>Include available artwork.</summary>
    PlainPaper,
    /// <summary>Omit artwork already printed on the sheet.</summary>
    PreprintedPaper
}
