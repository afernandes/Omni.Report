using Reporting.Expressions;

namespace Reporting.Layout.Pagination;

/// <summary>One row of the Detail iteration. <see cref="Fields"/> is the "live" row (sets
/// the unqualified <c>Fields.X</c> resolution); <see cref="SourceRows"/> carries the
/// per-source current rows used for qualified <c>Fields.SourceName.X</c> references —
/// in master-detail iteration this includes both the parent and the child rows.</summary>
internal sealed record IterationRow(
    IReadOnlyList<KeyValuePair<string, object?>> Fields,
    IReadOnlyDictionary<string, IReadOnlyList<KeyValuePair<string, object?>>>? SourceRows = null,
    object?[]? GroupInstances = null)
{
    internal void PublishSources(ReportExpressionContext context, CancellationToken token, string? fallback = null)
    {
        if (SourceRows is { Count: > 0 })
        {
            foreach (var (name, row) in SourceRows)
            {
                token.ThrowIfCancellationRequested();
                context.SetSourceCurrentRow(name, row);
            }
        }
        else if (fallback is not null)
        {
            context.SetSourceCurrentRow(fallback, Fields);
        }
    }
}
