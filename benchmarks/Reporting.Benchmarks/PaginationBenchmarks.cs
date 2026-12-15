using BenchmarkDotNet.Attributes;
using Reporting.CodeFirst;
using Reporting.Layout;

namespace Reporting.Benchmarks;

/// <summary>
/// The core engine benchmark: how pagination scales with row count, in both time and allocation.
///
/// <para>This is the measurement the roadmap's streaming item (15) waits on. The paginator materialises every
/// data source into memory before laying out; whether replacing that with real streaming is worth the
/// restructuring depends on how the allocation actually grows here — <c>[MemoryDiagnoser]</c> reports
/// allocated bytes per operation, so "memory is proportional to the dataset" stops being a claim and becomes
/// a number.</para>
/// </summary>
[MemoryDiagnoser]
[SimpleJob(warmupCount: 1, iterationCount: 3)] // enough signal without a 20-minute run; raise for a real study
public class PaginationBenchmarks
{
    private sealed record Venda(string Cliente, string Produto, decimal Total, DateTime Data);

    [Params(1_000, 10_000, 100_000)]
    public int Rows { get; set; }

    private Report _report = null!;

    [GlobalSetup]
    public void Setup()
    {
        var data = Enumerable.Range(0, Rows)
            .Select(i => new Venda($"Cliente {i % 500:000}", $"Produto {i % 40:00}", (i % 997) * 1.5m,
                new DateTime(2026, 1, 1).AddDays(i % 365)))
            .ToArray();

        _report = ReportBuilder.Create("Bench")
            .Page(p => p.A4().Portrait().Margins(15))
            .DataSource("Vendas", data)
            .DetailDataSet("Vendas")
            .Detail(d => d.Height(6)
                .Text("{Fields.Cliente}").At(0, 0).Size(60, 5)
                .Text("{Fields.Produto}").At(62, 0).Size(50, 5)
                .Text("{Fields.Total:C}").At(114, 0).Size(30, 5).AlignRight())
            .Build();
    }

    /// <summary>Straight pagination — one pass, no Page.Total, no grouping.</summary>
    [Benchmark(Baseline = true)]
    public async Task<int> Paginate()
    {
        var rendered = await _report.PaginateAsync();
        return rendered.Pages.Count;
    }
}
