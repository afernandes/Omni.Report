using System.Collections;
using Reporting.Layout;

namespace Reporting.Output.Tests;

internal sealed class ObservedPages(IReadOnlyList<RenderedPage> pages) : IReadOnlyList<RenderedPage>
{
    public List<int> Reads { get; } = [];
    public int Count => pages.Count;
    public RenderedPage this[int index]
    {
        get
        {
            Reads.Add(index);
            return pages[index];
        }
    }

    public IEnumerator<RenderedPage> GetEnumerator() => Enumerable.Range(0, Count).Select(i => this[i]).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
