using System.Collections;
using Reporting.Layout;

namespace Reporting.Output.Pdf.Protection;

/// <summary>Check physical page numbers on demand without materializing a prepared document.</summary>
internal sealed class AuthorizedPdfPages(IReadOnlyList<RenderedPage> pages, int firstPage) : IReadOnlyList<RenderedPage>
{
    public int Count => pages.Count;

    public RenderedPage this[int index]
    {
        get
        {
            var page = pages[index];
            if (page.PageNumber != firstPage + index)
                throw new InvalidOperationException("The selected PDF pages changed after authorization.");
            return page;
        }
    }

    public IEnumerator<RenderedPage> GetEnumerator()
    {
        for (var index = 0; index < Count; index++)
            yield return this[index];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
