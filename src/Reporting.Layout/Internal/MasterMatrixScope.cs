using System.Globalization;
using Reporting.Data;
using Reporting.Elements;
using Reporting.Expressions;
using Row = System.Collections.Generic.IReadOnlyList<System.Collections.Generic.KeyValuePair<string, object?>>;

namespace Reporting.Layout.Internal;

/// <summary>Resolves related matrix rows against this report pass's filtered, ordered datasets.</summary>
internal sealed class MasterMatrixScope
{
    private readonly Dictionary<ReportElement, DataRelation> _bindings = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<DataRelation, Dictionary<object, List<Row>>> _indexes = [];
    private readonly IReadOnlyDictionary<string, List<Row>> _sources;
    private readonly CancellationToken _cancellationToken;

    internal MasterMatrixScope(ReportDefinition report, IReadOnlyDictionary<string, List<Row>> sources,
        CancellationToken cancellationToken)
    {
        _sources = sources;
        _cancellationToken = cancellationToken;
        foreach (var matrix in DetailMatrices(report.Detail.Elements))
        {
            if (matrix.ResolveMasterRelation(report) is { } relation) _bindings[matrix] = relation;
        }
    }

    internal static IEnumerable<TablixElement> DetailMatrices(IEnumerable<ReportElement> elements)
    {
        foreach (var element in elements)
        {
            if (element is TablixElement matrix && BandRenderer.IsMatrix(matrix)) yield return matrix;
            if (element is RectangleElement container)
            {
                foreach (var child in DetailMatrices(container.Children)) yield return child;
            }
        }
    }

    internal DataRelation? RelationFor(ReportElement element) => _bindings.GetValueOrDefault(element);

    internal IReadOnlyList<Row> GetRows(ReportElement original, IReportExpressionContext context, out string? childSource)
    {
        childSource = null;
        if (!_bindings.TryGetValue(original, out var relation)) return [];
        childSource = relation.ChildSource;
        var key = NormalizeKey(context.GetSource(relation.ParentSource)?[relation.ParentField]);
        if (key is null || !_sources.TryGetValue(childSource, out var children)) return [];
        if (!_indexes.TryGetValue(relation, out var index))
        {
            index = BuildIndex(children, relation.ChildField);
            _indexes.Add(relation, index);
        }
        return index.TryGetValue(key, out var matches) ? matches : [];
    }

    private Dictionary<object, List<Row>> BuildIndex(List<Row> children, string field)
    {
        var index = new Dictionary<object, List<Row>>();
        foreach (var child in children)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            var key = NormalizeKey(child.FirstOrDefault(pair => SameName(pair.Key, field)).Value);
            if (key is null) continue;
            if (!index.TryGetValue(key, out var matches))
            {
                matches = [];
                index.Add(key, matches);
            }
            matches.Add(child);
        }
        return index;
    }

    private static object? NormalizeKey(object? key)
    {
        if (key is null or DBNull) return null;
        if (key is byte or sbyte or short or ushort or int or uint or long or ulong or decimal)
        {
            return Convert.ToDecimal(key);
        }
        if (key is float or double)
        {
            // A direct decimal cast rounds double keys to 15 significant digits and can merge masters.
            double value = Convert.ToDouble(key);
            if (!double.IsFinite(value)) return null;
            string exact = value.ToString("R", CultureInfo.InvariantCulture);
            if (decimal.TryParse(exact, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                && (double)number == value)
            {
                return number;
            }
            return value;
        }
        return key;
    }

    private static bool SameName(string? left, string? right)
        => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
