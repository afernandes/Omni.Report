using Reporting.Common;
using Reporting.Layout;

namespace Reporting.Output.Tests;

internal sealed class StoredPageSource(RenderedReport document) : IPreparedPageSource
{
    public string Name => document.Name;
    public int PageCount => document.PageCount;
    public EquatableArray<PaginationDiagnostic> Diagnostics => document.Diagnostics;
    public ObservedPages? LastReader { get; private set; }

    public IRenderedPageReader OpenPages(IEnumerable<int>? indexes = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selected = indexes ?? Enumerable.Range(0, PageCount);
        LastReader = new ObservedPages(selected.Select(index => document.Pages[index]).ToArray());
        return LastReader;
    }
}
