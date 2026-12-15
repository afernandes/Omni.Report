using BenchmarkDotNet.Attributes;
using Reporting.CodeFirst;
using Reporting.Layout;

namespace Reporting.Benchmarks;

/// <summary>
/// Isolates the cost of the SECOND layout pass. <c>Page.Total</c> (and last-page gating) force the paginator
/// to run the whole layout twice, because the page count is only known after the first pass. Comparing this
/// with <see cref="PaginationBenchmarks.Paginate"/> shows what that convenience costs.
/// </summary>
[MemoryDiagnoser]
[SimpleJob(warmupCount: 1, iterationCount: 3)]
public class TwoPassBenchmarks
{
    private sealed record Linha(string Nome);

    [Params(10_000)]
    public int Rows { get; set; }

    private Report _onePass = null!;
    private Report _twoPass = null!;

    [GlobalSetup]
    public void Setup()
    {
        var data = Enumerable.Range(0, Rows).Select(i => new Linha($"Item {i}")).ToArray();

        _onePass = Build(data, withPageTotal: false);
        _twoPass = Build(data, withPageTotal: true);
    }

    private static Report Build(Linha[] data, bool withPageTotal)
    {
        var b = ReportBuilder.Create("Bench")
            .Page(p => p.A4().Portrait().Margins(15))
            .DataSource("Itens", data)
            .DetailDataSet("Itens")
            .Detail(d => d.Height(6).Text("{Fields.Nome}").At(0, 0).Size(80, 5));

        return withPageTotal
            ? b.PageFooter(f => f.Height(8).Text("{Page.Number} de {Page.Total}").At(0, 1).Size(80, 5)).Build()
            : b.Build();
    }

    [Benchmark(Baseline = true)]
    public async Task<int> SinglePass() => (await _onePass.PaginateAsync()).Pages.Count;

    /// <summary>Page.Total forces a full second layout pass.</summary>
    [Benchmark]
    public async Task<int> TwoPasses() => (await _twoPass.PaginateAsync()).Pages.Count;
}
