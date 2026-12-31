using Reporting.Common;
using Reporting.Layout.Primitives;
using Reporting.Paper;

namespace Reporting.Layout;

/// <summary>The full output of the paginator: an ordered set of <see cref="RenderedPage"/>.</summary>
public sealed record RenderedReport(
    string Name,
    EquatableArray<RenderedPage> Pages)
{
    /// <summary>Optional execution metadata, independent of the reader's locale.</summary>
    public DocumentGlobalization? Globalization { get; init; }

    /// <summary>Unsupported definition features encountered by pagination, including nested reports.</summary>
    public EquatableArray<PaginationDiagnostic> Diagnostics { get; init; } = EquatableArray<PaginationDiagnostic>.Empty;

    /// <summary>Reads section labels and bookmarks in physical page order without rendering images.</summary>
    public IReadOnlyList<ReportSection> GetSections()
    {
        var index = new Internal.ReportSectionIndex();
        for (int i = 0; i < Pages.Count; i++)
        {
            index.AddPage(Pages[i], i);
        }
        return index.Sections;
    }

    /// <summary>Number of pages produced. Zero when the report rendered nothing at all.</summary>
    public int PageCount => Pages.Count;
}
