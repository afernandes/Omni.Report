using System.Globalization;
using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Layout.Internal;

internal static partial class TablixRenderer
{
    /// <summary>Groups one matrix occurrence. Measuring and drawing its tiles share these leaf values.</summary>
    internal sealed class MatrixPlan
    {
        // Each group tree interns its leaf paths. The same path arrays identify the input and output cells.
        private readonly Dictionary<(string[] Row, string[] Col), decimal[]> _intersections = new();

        public MatrixMeasure[] Measures { get; }
        public List<string[]> RowLeaves { get; }
        public List<string[]> ColumnLeaves { get; }
        public List<MatrixRow> BodyRows { get; } = [];
        private List<VCol> Columns { get; } = [];
        public int PhysicalColumnCount => Columns.Count * Measures.Length;
        public int RowLevels { get; }
        public int ColumnLevels { get; }
        public int HeaderRows => ColumnLevels + (Measures.Length > 1 ? 1 : 0);

        private readonly MatrixDrillthroughIndex? _details;

        public ReportDrillthrough? DetailAt(int row, int physicalColumn)
        {
            var column = GetColumn(physicalColumn);
            return _details is null || column.IsSubtotal ? null : _details.Get(RowLeaves[row], ColumnLeaves[column.Leaf]);
        }

        public MatrixPlan(TablixElement tablix, IReadOnlyList<IReadOnlyList<KeyValuePair<string, object?>>> rows,
            ExpressionEvaluator evaluator, TemplateRenderer templates, IReportExpressionContext context,
            IReadOnlyDictionary<string, Style>? namedStyles, CancellationToken cancellationToken, int? strictMeasure = null, bool strictAnalysis = false)
        {
            var rowGroups = tablix.RowGroups.Where(g => !string.IsNullOrWhiteSpace(g.GroupExpression)).ToArray();
            var columnGroups = tablix.ColumnGroups.Where(g => !string.IsNullOrWhiteSpace(g.GroupExpression)).ToArray();
            RowLevels = rowGroups.Length;
            ColumnLevels = columnGroups.Length;
            Measures = tablix.GetMeasureCells().DefaultIfEmpty().Select(cell => new MatrixMeasure(cell, evaluator, namedStyles)).ToArray();
            var rowTree = new GroupNode();
            var columnTree = new GroupNode();
            if (tablix.Action is { Kind: ActionKind.DrillthroughReport, DrillthroughReportName.Length: > 0 } action)
                _details = new MatrixDrillthroughIndex(action);
            foreach (var row in rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var rowContext = new RowScopedContext(context, row, tablix.DataSetName);
                var rowPath = rowTree.Add(EvaluatePath(rowGroups, rowContext), rowContext);
                var columnPath = columnTree.Add(EvaluatePath(columnGroups, rowContext), rowContext);
                _details?.Include(rowPath, columnPath, evaluator, rowContext);
                if (!_intersections.TryGetValue((rowPath, columnPath), out var values))
                {
                    values = new decimal[Measures.Length];
                    _intersections.Add((rowPath, columnPath), values);
                }
                for (int i = 0; i < Measures.Length; i++)
                {
                    values[i] += Measures[i].EvaluateContribution(evaluator, rowContext, strictAnalysis || strictMeasure == i);
                }
            }
            for (int i = 0; i < Measures.Length; i++)
            {
                Measures[i].ReconcileCurrency(_intersections, i, context.Culture);
            }
            rowTree.Sort(rowGroups, evaluator);
            columnTree.Sort(columnGroups, evaluator);
            RowLeaves = rowTree.Leaves();
            ColumnLeaves = columnTree.Leaves();
            foreach (var (start, end, level, label) in ExpandAxis(RowLeaves, RowLevels, tablix.RowSubtotals, tablix, context.Culture))
            {
                BodyRows.Add(new MatrixRow(label is not null, end, label ?? string.Empty, start, end, level));
            }
            foreach (var (start, end, _, label) in ExpandAxis(ColumnLeaves, ColumnLevels, tablix.ColumnSubtotals, tablix, context.Culture))
            {
                Columns.Add(label is null ? VCol.LeafCol(end) : VCol.Subtotal(start, end, label));
            }

            string[] EvaluatePath(TablixGroup[] groups, RowScopedContext rowContext)
            {
                var path = new string[groups.Length];
                for (int i = 0; i < groups.Length; i++)
                {
                    path[i] = Resolve(evaluator, templates, groups[i].GroupExpression!, rowContext);
                }
                return path;
            }
        }

        internal bool TryGetIntersection(string[] row, string[] column, out decimal[] values)
            => _intersections.TryGetValue((row, column), out values!);

        public Unit GridHeight(Unit emptyHeight) => BodyRows.Count == 0
            ? emptyHeight
            : Unit.FromMm((HeaderRows + BodyRows.Count) * RowHeightMm);

        public VCol GetColumn(int physicalColumn) => Columns[physicalColumn / Measures.Length];

        internal decimal Total(int measure) => _intersections.Values.Sum(values => values[measure]);

        public decimal GetValue(int firstRow, int lastRow, int physicalColumn)
        {
            var column = GetColumn(physicalColumn);
            int measure = physicalColumn % Measures.Length;
            decimal total = 0m;
            for (int r = firstRow; r <= lastRow; r++)
            {
                for (int c = column.Start; c <= column.End; c++)
                {
                    if (_intersections.TryGetValue((RowLeaves[r], ColumnLeaves[c]), out var values))
                    {
                        total += values[measure];
                    }
                }
            }
            return total;
        }

        // Close inner groups first at each boundary. Both axes use ranges over the same reconciled leaves.
        private static IEnumerable<(int Start, int End, int Level, string? Label)> ExpandAxis(
            List<string[]> leaves, int levels, bool includeTotals, TablixElement tablix, CultureInfo culture)
        {
            var starts = new int[levels];
            for (int i = 0; i < leaves.Count; i++)
            {
                yield return (i, i, 0, null);
                if (!includeTotals)
                {
                    continue;
                }
                for (int level = levels - 2; level >= 0; level--)
                {
                    if (i + 1 < leaves.Count && SamePrefix(leaves[i], leaves[i + 1], level))
                    {
                        break;
                    }
                    string label = SafeLabel(tablix.SubtotalLabel ?? "Total {0}", leaves[i][level], culture);
                    yield return (starts[level], i, level, label);
                    starts[level] = i + 1;
                }
            }
            if (includeTotals && leaves.Count > 0)
            {
                yield return (0, leaves.Count - 1, levels, tablix.GrandTotalLabel ?? "Total geral");
            }
        }
    }

    private static bool SamePrefix(string[] left, string[] right, int level) =>
        left.AsSpan(0, level + 1).SequenceEqual(right.AsSpan(0, level + 1));
}
