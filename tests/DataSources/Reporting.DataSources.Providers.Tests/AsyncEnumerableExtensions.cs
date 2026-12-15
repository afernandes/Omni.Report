using FluentAssertions;
using Reporting.DataSources;
using Reporting.DataSources.Json;
using Xunit;

namespace Reporting.DataSources.Providers.Tests;

/// <summary>Convenience extension — turns an async sequence into a list (test code only).</summary>
internal static class AsyncEnumerableExtensions
{
    public static async Task<List<IReportRecord>> ToListAsync(
        this IAsyncEnumerable<IReportRecord> source, CancellationToken ct = default)
    {
        var list = new List<IReportRecord>();
        await foreach (var item in source.WithCancellation(ct)) list.Add(item);
        return list;
    }
}
