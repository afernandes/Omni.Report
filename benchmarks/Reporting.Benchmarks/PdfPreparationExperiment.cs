using System.Collections;
using Reporting.Layout;
using Reporting.Layout.Primitives;

namespace Reporting.Benchmarks;

/// <summary>Benchmark only. Simulates a trusted, precomputed first pass on local fixtures.</summary>
internal sealed class PdfPreparationExperiment : IReadOnlyList<RenderedPage>
{
    private readonly IRenderedPageReader _metadata;
    private readonly IRenderedPageReader _pages;
    private int _reads;

    public PdfPreparationExperiment(IRenderedPageReader metadata, IRenderedPageReader pages)
    {
        if (metadata.Count != pages.Count) throw new InvalidDataException("Mismatched page counts.");
        _metadata = metadata;
        _pages = pages;
    }

    public static void Create(string input, string output)
    {
        using var package = RenderedReportFile.OpenPackage(input);
        using var pages = package.OpenPages();
        var projection = pages.Select(page => page with
        {
            Primitives = new(page.Primitives.Where(item => item is DrawTextPrimitive || item.BookmarkId is not null))
        });
        using var stream = new FileStream(output, FileMode.CreateNew, FileAccess.Write);
        RenderedReportFile.SavePackage(new RenderedReport(package.Name, new(projection)), stream);
    }

    public int Count => _pages.Count;

    public RenderedPage this[int index]
    {
        get
        {
            if (index != _reads % Count || _reads >= Count * 2)
                throw new InvalidOperationException("Expected two sequential passes.");
            return _reads++ < Count ? _metadata[index] : _pages[index];
        }
    }

    public IEnumerator<RenderedPage> GetEnumerator()
    {
        for (int index = 0; index < Count; index++) yield return this[index];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
