using FluentAssertions;
using Reporting.DataSources;
using Reporting.DataSources.Enumerable;
using Xunit;

namespace Reporting.DataSources.Tests;

internal static class AsyncEnumeratorExtensions
{
    public static async Task<T?> NextAsync<T>(this IAsyncEnumerator<T> en)
        => await en.MoveNextAsync() ? en.Current : default;
}
