using System.Runtime.CompilerServices;

namespace Reporting.DataSources;

internal sealed class PreviewDataSource(IReportDataSource inner, int? limit, Action<int> report) : IReportDataSource
{
    public string Name => inner.Name;
    public IReportRecordSchema Schema => inner.Schema;

    public async IAsyncEnumerable<IReportRecord> ReadAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var count = 0;
        cancellationToken.ThrowIfCancellationRequested();
        report(0);
        await foreach (var row in inner.ReadAsync(cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            report(++count);
            yield return row;
            if (count == limit) yield break;
        }
    }
}
