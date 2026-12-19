using Reporting.Bands;
using Reporting.Common;
using Reporting.Expressions;

namespace Reporting.Layout.Pagination;

/// <summary>Tracks the open prefix of nested groups and the row their footers must see.</summary>
internal sealed class GroupStack(
    EquatableArray<GroupBand> groups,
    ReportExpressionContext context,
    BandEmitter? emitter,
    CancellationToken cancellationToken)
{
    private readonly object?[] _instances = new object?[groups.Count];
    private IReadOnlyList<KeyValuePair<string, object?>>? _lastRow;

    internal int OpenCount { get; private set; }

    internal void Transition(object?[] keys, object?[]? instances)
    {
        for (int depth = 0; depth < OpenCount; depth++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Equals(_instances[depth], instances?[depth] ?? keys[depth])) continue;
            if (_lastRow is not null) context.SetCurrentRowNoSnapshot(_lastRow);
            CloseFrom(depth);
            break;
        }

        // All new accumulators receive the first row before their headers are rendered.
        for (int depth = OpenCount; depth < groups.Count; depth++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            context.BeginGroup(groups[depth].Name, keys[depth]);
        }
    }

    internal void Commit(IReadOnlyList<KeyValuePair<string, object?>> row) => _lastRow = row;

    internal void MarkOpen(object? instance) => _instances[OpenCount++] = instance;

    internal void CloseAll() => CloseFrom(0);

    private void CloseFrom(int first)
    {
        while (OpenCount > first)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int depth = OpenCount - 1;
            emitter?.CloseGroup(groups[depth], depth);
            _instances[depth] = null;
            OpenCount = depth;
            context.EndGroup();
        }
    }
}
