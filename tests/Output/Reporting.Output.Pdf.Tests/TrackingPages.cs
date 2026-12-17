using System.Collections;
using Reporting.Layout;

namespace Reporting.Output.Pdf.Tests;

internal sealed class TrackingPages(int cancelAt, CancellationTokenSource cancellation) : IReadOnlyList<RenderedPage>
{
    public List<int> Reads { get; } = [];
    public int Count => 3;

    public RenderedPage this[int index]
    {
        get
        {
            Reads.Add(index);
            if (Reads.Count == cancelAt) cancellation.Cancel();
            return IndexedPdfTests.Page(index + 1);
        }
    }

    public IEnumerator<RenderedPage> GetEnumerator()
    {
        for (int i = 0; i < Count; i++) yield return this[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
