using System.Runtime.CompilerServices;
using Reporting.DataSources;

namespace Reporting.Designer.Blazor.Features.Tablix.Data;

internal sealed class MatrixSampleSource(IReportDataSource source, int skip, int count) : IReportDataSource
{
    public const int Limit = 50;
    public string Name => source.Name;
    public IReportRecordSchema Schema => source.Schema;
    public int RowsRead { get; private set; }

    public async IAsyncEnumerable<IReportRecord> ReadAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        int remaining = Math.Min(count, Limit);
        if (remaining <= 0) yield break;
        int offset = skip;
        RowsRead = 0;
        await foreach (var record in source.ReadAsync(cancellationToken).WithCancellation(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (offset-- > 0) continue;
            RowsRead++;
            yield return record;
            if (--remaining == 0) yield break;
        }
    }
}
