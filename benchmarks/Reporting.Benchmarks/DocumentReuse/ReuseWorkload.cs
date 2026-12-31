using Reporting.CodeFirst;
using Reporting.DataSources;
using Reporting.DataSources.Enumerable;
using Reporting.DataSources.Sqlite;
using Reporting.Layout;

namespace Reporting.Benchmarks.DocumentReuse;

internal sealed class ReuseWorkload
{
    private static readonly byte[] Logo = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

    public ReuseSource Source { get; }
    public PaginationRequest Request { get; }
    public int Rows { get; }
    public string Scenario { get; }
    public string Prefix { get; }

    public ReuseWorkload(string scenario, int count, int key)
    {
        Rows = count;
        Scenario = scenario;
        Prefix = $"K{key}-";
        var items = Enumerable.Range(1, count).Select(id => new { Id = id, Store = (id - 1) / 100, Amount = 1m });
        var builder = ReportBuilder.Create("Sales").DataSource("Sales", items).DetailDataSet("Sales");
        if (scenario == "grouped")
        {
            builder.Group("Store", "Fields.Store", group => group
                .Header(b => b.Height(6).Text("Store {Fields.Store}").Bounds(0, 0, 50, 6))
                .Footer(b => b.Height(6).Text("{Sum(Fields.Amount, 'Group'):F0}").Bounds(0, 0, 50, 6)));
        }
        if (scenario == "labels")
            builder.Page(page => page.Columns(3, 3).Labels(24, 2));
        var report = builder.Detail(b =>
        {
            b.Height(scenario == "labels" ? 24 : 6).Text(Prefix + "{Fields.Id}").Bounds(0, 0, 45, 6);
            if (scenario == "images")
                b.Image(bytes: Logo).Bounds(50, 0, 6, 6);
        }).Build();

        IReportDataSource data = scenario == "slow"
            ? new SqliteDataSource("Sales", "Data Source=:memory:;Pooling=False",
                "WITH RECURSIVE rows(Id) AS (VALUES(1) UNION ALL SELECT Id+1 FROM rows WHERE Id < @count) SELECT Id FROM rows",
                new Dictionary<string, object?> { ["@count"] = count })
            : CreateSource(items);
        Source = new ReuseSource(data, scenario == "slow" ? 100 : 0);
        var registry = new DataSourceRegistry();
        registry.Register(Source);
        Request = new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = registry,
            OrderedGroupFields = scenario == "grouped" ? ["Store"] : []
        };
    }

    private static IReportDataSource CreateSource<T>(IEnumerable<T> rows) => new EnumerableDataSource<T>("Sales", rows);
}
