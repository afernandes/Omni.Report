using BenchmarkDotNet.Attributes;
using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Layout;

namespace Reporting.Benchmarks;

[MemoryDiagnoser]
[InProcess]
[WarmupCount(2)]
[IterationCount(5)]
public class MatrixMeasureBenchmarks
{
    [Params(1, 2, 3)]
    public int Measures { get; set; }

    private Report _report = null!;

    [GlobalSetup]
    public void Setup()
    {
        var rows = Enumerable.Range(0, 1000).Select(i => new
        {
            Store = i % 25, Period = i / 25 % 4, Units = i % 5 + 1, Revenue = i * 0.01m
        }).ToArray();
        _report = ReportBuilder.Create("Sales").DataSource("Sales", rows)
            .ReportHeader(h => h.Height(10).Tablix(m =>
            {
                m.RowGroup("Fields.Store").ColumnGroup("Fields.Period").Cell("Fields.Units");
                if (Measures >= 2)
                {
                    m.Measure("Revenue", "Fields.Revenue");
                }
                if (Measures >= 3)
                {
                    m.Measure("Sales", "Fields.Units", TablixAggregation.Count);
                }
                m.RowSubtotals().ColumnSubtotals();
            }).At(0, 0).Size(180, 10)).Detail(d => d.Height(0)).Build();
    }

    [Benchmark]
    public Task<RenderedReport> Paginate() => _report.PaginateAsync();
}
