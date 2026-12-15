using FluentAssertions;
using Microsoft.Data.Sqlite;
using Reporting.DataSources;
using Reporting.DataSources.AdoNet;
using Reporting.DataSources.Sqlite;
using Xunit;

namespace Reporting.DataSources.AdoNet.Tests;

internal static class AsyncEnumerableExtensions
{
    public static async ValueTask<List<T>> ToListAsync<T>(this IAsyncEnumerable<T> source)
    {
        var list = new List<T>();
        await foreach (var item in source) list.Add(item);
        return list;
    }

    public static async ValueTask<T> FirstAsync<T>(this IAsyncEnumerable<T> source)
    {
        await foreach (var item in source) return item;
        throw new InvalidOperationException("Sequence contains no elements.");
    }

    public static IAsyncEnumerable<TResult> Select<TSource, TResult>(
        this IAsyncEnumerable<TSource> source, Func<TSource, TResult> selector)
        => SelectImpl(source, selector);

    private static async IAsyncEnumerable<TResult> SelectImpl<TSource, TResult>(
        IAsyncEnumerable<TSource> source, Func<TSource, TResult> selector)
    {
        await foreach (var item in source) yield return selector(item);
    }
}
