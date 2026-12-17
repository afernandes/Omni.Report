namespace Reporting.Layout;

/// <summary>Optional navigation index available without opening individual pages.</summary>
public interface IReportSectionSource
{
    /// <summary>Navigation destinations in document order.</summary>
    IReadOnlyList<ReportSection> Sections { get; }
}
