using System.Globalization;
using System.Text.RegularExpressions;
using Reporting.Geometry;
using Reporting.Layout.Primitives;

namespace Reporting.Layout.Tabular;

/// <summary>
/// A 2D grid reconstructed from a <see cref="RenderedReport"/>'s <see cref="DrawTextPrimitive"/>s
/// by clustering their X / Y coordinates into columns and rows. This is the cell-based
/// projection that powers tabular exporters (XLSX, CSV, Markdown).
/// </summary>
/// <remarks>
/// <para>Heuristic — not a perfect cell extraction. Works very well for reports that already
/// have a tabular structure (data rows with consistent X for each column). Less ideal for
/// free-form documents, where it still produces a usable grid but with sparse rows.</para>
///
/// <para>Y-clustering tolerance: 2.5mm (≈100 mils). Anything within that vertical band
/// collapses into the same row.</para>
///
/// <para>X-clustering tolerance: 3.8mm (≈150 mils). New columns are inserted preserving
/// X-sort; existing rows get their cells shifted right when a column is inserted before them.</para>
/// </remarks>
public sealed partial class LayoutPrimitiveGrid
{
    /// <summary>Absolute X coordinates (in mils) of each column anchor, in left-to-right order.</summary>
    public List<int> ColumnXs { get; } = [];

    /// <summary>Rows in top-to-bottom order across all pages.</summary>
    public List<GridRow> Rows { get; } = [];

    /// <summary>Total number of columns.</summary>
    public int ColumnCount => ColumnXs.Count;

    /// <summary>How many primitives of each kind this grid could NOT represent, keyed by primitive type name
    /// (e.g. <c>"DrawImagePrimitive"</c>). The grid is text-only by design — it is what the data-oriented
    /// exporters (Excel, CSV, Markdown) build on — so charts, images, barcodes, gauges and maps have no cell
    /// to live in. Exposing the tally lets those exporters WARN instead of dropping content silently.
    /// Empty for a pure-text report.</summary>
    public IReadOnlyDictionary<string, int> DroppedPrimitives => _dropped;

    private readonly Dictionary<string, int> _dropped = new(StringComparer.Ordinal);

    /// <summary>Builds a grid from every text primitive in <paramref name="report"/>, clustering
    /// across all pages with cumulative Y offsets so rows don't collide. Non-text primitives are tallied in
    /// <see cref="DroppedPrimitives"/> instead of vanishing unnoticed.</summary>
    public static LayoutPrimitiveGrid Build(RenderedReport report) => Build(report, useRowRoles: false);

    /// <summary>Builds the same physical grid using only explicit layout roles for classification.</summary>
    public static LayoutPrimitiveGrid BuildSemantic(RenderedReport report) => Build(report, useRowRoles: true);

    private static LayoutPrimitiveGrid Build(RenderedReport report, bool useRowRoles)
    {
        ArgumentNullException.ThrowIfNull(report);
        var grid = new LayoutPrimitiveGrid();

        // Phase 1: collect all non-empty text primitives with absolute Y (across pages).
        var entries = new List<(int PageIndex, Unit Y, Unit X, string Text, DrawTextPrimitive Source)>();
        var backgrounds = new List<(int Page, Rectangle Bounds, Reporting.Styling.Color Color)>();
        Unit pageOffset = Unit.Zero;
        for (int pageIndex = 0; pageIndex < report.PageCount; pageIndex++)
        {
            var page = report.Pages[pageIndex];
            foreach (var p in page.Primitives)
            {
                if (p is DrawRectanglePrimitive { IsBackground: true, CornerRadius.Mils: 0, Fill: { HasGradient: false, Color.A: 255 } fill })
                {
                    var bounds = p.Bounds;
                    if (p.ClipBounds is { } clip)
                    {
                        var left = Math.Max(bounds.X.Mils, clip.X.Mils);
                        var top = Math.Max(bounds.Y.Mils, clip.Y.Mils);
                        var right = Math.Min(bounds.Right.Mils, clip.Right.Mils);
                        var bottom = Math.Min(bounds.Bottom.Mils, clip.Bottom.Mils);
                        bounds = new Rectangle(new Unit(left), new Unit(top), new Unit(right - left), new Unit(bottom - top));
                    }
                    backgrounds.Add((pageIndex, bounds with { Y = bounds.Y + pageOffset }, fill.Color));
                    continue;
                }
                if (p is not DrawTextPrimitive text)
                {
                    // Not representable in a text grid — tally it so the exporter can report the loss.
                    var name = p.GetType().Name;
                    grid._dropped[name] = grid._dropped.TryGetValue(name, out var n) ? n + 1 : 1;
                    continue;
                }
                if (string.IsNullOrWhiteSpace(text.Text) && text.TableCell is null)
                {
                    continue;
                }
                var box = text.TableCell?.Bounds ?? text.Bounds;
                entries.Add((pageIndex, box.Y + pageOffset, box.X, text.Text, text));
            }
            pageOffset += page.PageSetup.PageHeight;
        }

        // Phase 2: cluster into rows by Y (tolerance ≈ 2.5mm), and columns by X (≈ 3.8mm).
        const int yToleranceMils = 100;
        foreach (var entry in entries.OrderBy(e => e.PageIndex).ThenBy(e => e.Y.Mils).ThenBy(e => e.X.Mils))
        {
            var row = grid.Rows.LastOrDefault();
            if (row is null || row.PageIndex != entry.PageIndex || entry.Y.Mils - row.Y.Mils > yToleranceMils)
            {
                row = new GridRow { PageIndex = entry.PageIndex, Y = entry.Y };
                grid.Rows.Add(row);
            }
            int colIndex = AssignColumn(grid, entry.X);
            row.Cells[colIndex] = entry.Text;
            row.Sources[colIndex] = entry.Source;
        }

        foreach (var (pageIndex, bounds, color) in backgrounds)
        {
            int first = grid.Rows.BinarySearch(new GridRow { PageIndex = pageIndex, Y = bounds.Y }, RowPositionComparer);
            int column = grid.ColumnXs.BinarySearch(bounds.X.Mils);
            int firstColumn = column < 0 ? ~column : column;
            for (int i = first < 0 ? ~first : first; i < grid.Rows.Count; i++)
            {
                var row = grid.Rows[i];
                if (row.PageIndex != pageIndex || row.Y >= bounds.Bottom) break;
                for (int c = firstColumn; c < grid.ColumnCount && grid.ColumnXs[c] < bounds.Right.Mils; c++)
                {
                    row.BackgroundColors[c] = color;
                }
            }
        }
        if (useRowRoles)
        {
            foreach (var row in grid.Rows)
            {
                // Mixed rows must never pin a detail record just because a neighbouring table has a header.
                RowKind? role = null;
                foreach (var source in row.Sources.Values)
                {
                    var next = source.RowRole ?? RowKind.Detail;
                    if (role.HasValue && role != next)
                    {
                        role = RowKind.Detail;
                        break;
                    }
                    role = next;
                }
                row.Kind = role ?? RowKind.Detail;
            }
        }
        else
        {
            ClassifyRows(grid);
        }
        return grid;
    }

    private static readonly IComparer<GridRow> RowPositionComparer = Comparer<GridRow>.Create((left, right) =>
    {
        int page = left.PageIndex.CompareTo(right.PageIndex);
        return page != 0 ? page : left.Y.Mils.CompareTo(right.Y.Mils);
    });

    private static int AssignColumn(LayoutPrimitiveGrid grid, Unit x)
    {
        const int xToleranceMils = 150;
        for (int i = 0; i < grid.ColumnXs.Count; i++)
        {
            if (Math.Abs(grid.ColumnXs[i] - x.Mils) <= xToleranceMils)
            {
                return i;
            }
        }
        // Insert preserving X-sort.
        int insert = 0;
        while (insert < grid.ColumnXs.Count && grid.ColumnXs[insert] < x.Mils)
        {
            insert++;
        }
        grid.ColumnXs.Insert(insert, x.Mils);
        // Existing rows are keyed by column index — shift everything ≥ insert by one.
        if (insert < grid.ColumnXs.Count - 1)
        {
            foreach (var row in grid.Rows)
            {
                var sources = row.Sources.ToArray();
                row.Sources.Clear();
                foreach (var kv in sources) row.Sources[kv.Key >= insert ? kv.Key + 1 : kv.Key] = kv.Value;
                var shifted = new Dictionary<int, string>();
                foreach (var kv in row.Cells)
                {
                    shifted[kv.Key >= insert ? kv.Key + 1 : kv.Key] = kv.Value;
                }
                row.Cells.Clear();
                foreach (var kv in shifted)
                {
                    row.Cells[kv.Key] = kv.Value;
                }
            }
        }
        return insert;
    }

    private static void ClassifyRows(LayoutPrimitiveGrid grid)
    {
        if (grid.Rows.Count == 0)
        {
            return;
        }
        grid.Rows[0].Kind = RowKind.Header;
        for (int i = 1; i < grid.Rows.Count; i++)
        {
            var row = grid.Rows[i];
            var values = row.Cells.Values;
            if (values.Any(v => SubtotalPattern().IsMatch(v)))
            {
                row.Kind = i == grid.Rows.Count - 1 ? RowKind.Total : RowKind.Subtotal;
            }
            else if (values.Count == 1 && values.First().Length > 3 && !LooksLikeNumber(values.First()))
            {
                row.Kind = RowKind.GroupHeader;
            }
        }
    }

    /// <summary>True when the value parses as a decimal under pt-BR (comma decimal) or invariant
    /// (dot decimal) conventions, after stripping the <c>R$</c> currency prefix and whitespace.</summary>
    public static bool LooksLikeNumber(string text) => TryParseDecimal(text) is not null;

    /// <summary>Attempts to extract a numeric value from the cell. Returns <c>null</c> when the
    /// cell is text-only. Used by exporters to decide between text and numeric output.</summary>
    public static decimal? TryParseDecimal(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        var cleaned = text.Replace("R$", "", StringComparison.Ordinal)
                          .Replace(" ", "", StringComparison.Ordinal)
                          .Trim();
        var digits = cleaned.TrimStart('-', '+');
        if (digits.Length > 1 && digits[0] == '0' && char.IsDigit(digits[1])) return null;
        if (cleaned.Contains(',') && cleaned.Contains('.'))
        {
            if (!text.Contains("R$", StringComparison.Ordinal)) return null;
            cleaned = cleaned.Replace(".", "", StringComparison.Ordinal);
        }
        cleaned = cleaned.Replace(',', '.');
        if (decimal.TryParse(cleaned, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var value))
        {
            return value;
        }
        return null;
    }

    /// <summary>Cheap heuristic: does the cell text carry a currency hint? Used by tabular
    /// exporters that distinguish between numeric and monetary columns.</summary>
    public static bool LooksLikeCurrency(string text)
        => text.Contains("R$", StringComparison.Ordinal)
        || text.Contains("$", StringComparison.Ordinal);

    [GeneratedRegex(@"\b(subtotal|total|sum)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex SubtotalPattern();
}
