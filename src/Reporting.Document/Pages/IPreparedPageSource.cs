using Reporting.Common;

namespace Reporting.Layout;

/// <summary>Provides selected physical pages without requiring a particular paginator or storage engine.</summary>
public interface IPreparedPageSource
{
    /// <summary>Document name used for the output job.</summary>
    string Name { get; }

    /// <summary>Reads document language and formatting without loading any physical page.</summary>
    DocumentGlobalization? Globalization => null;

    /// <summary>Number of pages available for selection. Throws if the source has been disposed.</summary>
    int PageCount { get; }

    /// <summary>Whether the index contains output artwork, excluding design guides.</summary>
    bool HasPageForms => false;

    /// <summary>Checks a zero-based page without decoding its content.</summary>
    bool HasPageForm(int index) => false;

    /// <summary>Diagnostics to retain when a driver needs a materialized document.</summary>
    EquatableArray<PaginationDiagnostic> Diagnostics { get; }

    /// <summary>Opens a disposable selection in the requested zero-based order, or all pages when omitted.</summary>
    IRenderedPageReader OpenPages(IEnumerable<int>? indexes = null, CancellationToken cancellationToken = default);
}
