using System.Globalization;

namespace Reporting.Paper;

/// <summary>Selects original physical pages without expanding ranges into individual numbers.</summary>
public sealed class WatermarkPages : IEquatable<WatermarkPages>
{
    private readonly (int Start, int End)[] _ranges = [];

    /// <summary>All pages, including single-page documents.</summary>
    public static WatermarkPages All { get; } = new("All");
    /// <summary>The first page only.</summary>
    public static WatermarkPages First { get; } = new("First");
    /// <summary>The last page only.</summary>
    public static WatermarkPages Last { get; } = new("Last");
    /// <summary>Even page numbers.</summary>
    public static WatermarkPages Even { get; } = new("Even");
    /// <summary>Odd page numbers.</summary>
    public static WatermarkPages Odd { get; } = new("Odd");

    /// <summary>Canonical selector name or comma-separated one-based inclusive ranges.</summary>
    public string Selection { get; }

    /// <summary>Parses a preset name or a list such as 1,3-5,8.</summary>
    public WatermarkPages(string selection)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(selection);
        Selection = selection.Trim();
        if (Selection is "All" or "First" or "Last" or "Even" or "Odd") return;

        var ranges = new List<(int Start, int End)>();
        foreach (var item in Selection.Split(','))
        {
            var pair = item.Split('-', 2);
            int start = ParseNumber(pair[0]);
            int end = pair.Length == 1 ? start : ParseNumber(pair[1]);
            if (end < start) throw new FormatException("The last page must not precede the first page.");
            ranges.Add((start, end));
        }
        ranges.Sort();
        var merged = new List<(int Start, int End)>();
        foreach (var range in ranges)
        {
            if (merged.Count == 0 || range.Start > (long)merged[^1].End + 1)
                merged.Add(range);
            else if (range.End > merged[^1].End)
                merged[^1] = (merged[^1].Start, range.End);
        }
        _ranges = merged.ToArray();
        Selection = string.Join(",", _ranges.Select(r => r.Start == r.End
            ? r.Start.ToString(CultureInfo.InvariantCulture)
            : FormattableString.Invariant($"{r.Start}-{r.End}")));
    }

    /// <summary>Tests a page before any print or export selection is applied.</summary>
    public bool Matches(int pageNumber, int? totalPages = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        if (totalPages < pageNumber) throw new ArgumentOutOfRangeException(nameof(totalPages));
        return Selection switch
        {
            "All" => true,
            "First" => pageNumber == 1,
            "Last" => pageNumber == (totalPages ?? throw new InvalidOperationException("Last requires a page count.")),
            "Even" => pageNumber % 2 == 0,
            "Odd" => pageNumber % 2 == 1,
            _ => Contains(pageNumber)
        };
    }

    private bool Contains(int number)
    {
        int low = 0, high = _ranges.Length - 1;
        while (low <= high)
        {
            int mid = low + (high - low) / 2;
            if (number < _ranges[mid].Start) high = mid - 1;
            else if (number > _ranges[mid].End) low = mid + 1;
            else return true;
        }
        return false;
    }

    private static int ParseNumber(string token) =>
        int.TryParse(token.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > 0
            ? value : throw new FormatException("Expected a positive page number.");

    /// <inheritdoc/>
    public bool Equals(WatermarkPages? other) => Selection == other?.Selection;
    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is WatermarkPages other && Equals(other);
    /// <inheritdoc/>
    public override int GetHashCode() => Selection.GetHashCode(StringComparison.Ordinal);
    /// <inheritdoc/>
    public override string ToString() => Selection;
}
