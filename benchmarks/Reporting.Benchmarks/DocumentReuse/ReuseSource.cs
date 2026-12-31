using System.Runtime.CompilerServices;
using Reporting.DataSources;

namespace Reporting.Benchmarks.DocumentReuse;

internal sealed class ReuseSource(IReportDataSource inner, int latencyMs) : IReportDataSource
{
    public string Name => inner.Name;
    public IReportRecordSchema Schema => inner.Schema;
    public int Reads { get; private set; }
    public int Rows { get; private set; }

    public async IAsyncEnumerable<IReportRecord> ReadAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        Reads++;
        if (latencyMs > 0)
            await Task.Delay(latencyMs, cancellationToken);
        await foreach (var row in inner.ReadAsync(cancellationToken))
        {
            Rows++;
            yield return row;
        }
    }
}
