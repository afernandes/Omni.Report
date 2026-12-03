using System.Runtime.CompilerServices;
using Reporting.DataSources;

namespace Reporting.Layout.Tests;

internal sealed class SequentialTestSource(int count, int? pauseAfter = null) : IReportDataSource
{
    public string Name => "Orders";
    public IReportRecordSchema Schema { get; } = new ReportRecordSchema([new ReportField("Id", typeof(int))]);
    public int ReadCalls { get; private set; }
    public int RowsRead { get; private set; }
    public bool Closed { get; private set; }

    public async IAsyncEnumerable<IReportRecord> ReadAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ReadCalls++;
        try
        {
            for (int index = 1; index <= count; index++)
            {
                if (RowsRead == pauseAfter)
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                }
                cancellationToken.ThrowIfCancellationRequested();
                RowsRead++;
                yield return new DictionaryRecord(Schema, new Dictionary<string, object?> { ["Id"] = index });
            }
        }
        finally
        {
            Closed = true;
        }
    }
}
