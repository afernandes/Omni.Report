using System.Collections;

namespace Reporting.Layout;

/// <summary>A read-only page selection backed by prepared storage. Each access reads one page.
/// Dispose the reader to release its claim on the temporary file.</summary>
public sealed class PreparedPageReader : IReadOnlyList<RenderedPage>, IDisposable
{
    private PreparedReport? _owner;
    private readonly int[]? _indexes;
    private readonly CancellationToken _cancellationToken;

    internal PreparedPageReader(PreparedReport owner, int[]? indexes, CancellationToken cancellationToken)
    {
        _owner = owner;
        _indexes = indexes;
        _cancellationToken = cancellationToken;
        Count = indexes?.Length ?? owner.PageCount;
    }

    /// <inheritdoc />
    public int Count { get; }

    /// <inheritdoc />
    public RenderedPage this[int index]
    {
        get
        {
            var owner = _owner ?? throw new ObjectDisposedException(nameof(PreparedPageReader));
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
            return owner.ReadPage(_indexes?[index] ?? index, _cancellationToken);
        }
    }

    /// <inheritdoc />
    public IEnumerator<RenderedPage> GetEnumerator()
    {
        for (int index = 0; index < Count; index++)
        {
            yield return this[index];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <inheritdoc />
    public void Dispose() => Interlocked.Exchange(ref _owner, null)?.ReleaseReader();
}
