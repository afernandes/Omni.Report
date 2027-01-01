using System.Collections;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Paper;

namespace Reporting.Viewer.Blazor;

/// <summary>Counts the PDF preflight and drawing passes without retaining decoded pages.</summary>
internal sealed class PdfProgressPages : IReadOnlyList<RenderedPage>
{
    private readonly IReadOnlyList<RenderedPage> _pages;
    private readonly IProgress<int> _progress;
    private readonly int _offset;
    private readonly PaperMode _paper;
    private int _read;
    private int _percent;

    public PdfProgressPages(IReadOnlyList<RenderedPage> pages, PageRange? range, IProgress<int> progress,
        PaperMode paper = PaperMode.UseDocumentSettings)
    {
        if (range?.To > pages.Count) throw new ArgumentOutOfRangeException(nameof(range));
        _pages = pages;
        _progress = progress;
        _paper = paper;
        _offset = (range?.From ?? 1) - 1;
        Count = range?.Count ?? pages.Count;
    }

    public int Count { get; }

    public RenderedPage this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
            var page = _pages[index + _offset];
            int percent = (int)Math.Min(99, 50L * _read++ / Count);
            if (percent > _percent)
            {
                _percent = percent;
                _progress.Report(percent);
            }
            return page.ForPaper(_paper);
        }
    }

    public IEnumerator<RenderedPage> GetEnumerator()
    {
        for (int i = 0; i < Count; i++) yield return this[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
