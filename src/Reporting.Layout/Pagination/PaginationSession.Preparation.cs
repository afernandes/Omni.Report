using System.Text.RegularExpressions;
using Reporting.Bands;
using Reporting.Data;
using Reporting.Elements;
using Reporting.Layout.Internal;

namespace Reporting.Layout.Pagination;

internal sealed partial class PaginationSession
{
    private ReportDefinition? ResolveSubreport(string id, PaginationRequest request)
    {
        if (!_resolvedSubreports.TryGetValue(id, out var definition))
        {
            _cancellationToken.ThrowIfCancellationRequested();
            definition = request.SubreportResolver?.Invoke(id);
            _resolvedSubreports[id] = definition;
        }
        return definition;
    }

    private IEnumerable<string> RequiredSources(PaginationRequest request)
    {
        var names = request.DataSources.Names.ToArray();
        var required = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var definitions = new Queue<(ReportDefinition Definition, int Depth)>();
        var seen = new HashSet<ReportDefinition>(ReferenceEqualityComparer.Instance);
        definitions.Enqueue((request.Definition, 0));
        while (definitions.TryDequeue(out var entry))
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (!seen.Add(entry.Definition)) continue;
            // A declaration alone does not consume data. Walk the bands first, then the
            // definitions of their sources to capture relation and lookup dependencies.
            var values = DefinitionInspection.Walk(entry.Definition with { DataSources = [] }, _cancellationToken,
                includeNestedReports: false).ToArray();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var regionDefault = ResolveDefaultRegionSource(entry.Definition,
                entry.Depth == 0 ? request.PrimaryDataSource : null, names);
            if (!names.Contains(regionDefault, StringComparer.OrdinalIgnoreCase)) regionDefault = names.FirstOrDefault();
            AddReferencedSources(values, names, used, regionDefault);
            var inspected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (entry.Definition.DataSources.FirstOrDefault(s => used.Contains(s.Name) && !inspected.Contains(s.Name)) is { } source)
            {
                inspected.Add(source.Name);
                AddReferencedSources(DefinitionInspection.Walk(source, _cancellationToken), names, used);
            }
            required.UnionWith(used);
            if (entry.Depth >= MaxSubreportDepth) continue;
            foreach (var sub in values.OfType<SubreportElement>())
            {
                var child = sub.InlineDefinition ?? (sub.ReportId is { Length: > 0 } id ? ResolveSubreport(id, request) : null);
                if (child is not null) definitions.Enqueue((child, entry.Depth + 1));
            }
        }
        return names.Where(required.Contains);
    }

    private static void AddReferencedSources(IEnumerable<object> values, string[] names, HashSet<string> required,
        string? regionDefault = null)
    {
        var strings = new List<string>();
        foreach (var value in values)
        {
            switch (value)
            {
                case ChartElement:
                    AddRegion(null);
                    break;
                case TablixElement table:
                    AddRegion(table.DataSetName);
                    break;
                case SparklineElement sparkline:
                    AddRegion(sparkline.DataSetName);
                    break;
                case MapElement map:
                    AddRegion(map.DataSetName);
                    break;
                case DetailBand { DataSetName: { } name }:
                    required.Add(name);
                    break;
                case SubDetailBand sub:
                    required.Add(sub.DataMember);
                    break;
                case DataRelation relation:
                    required.Add(relation.ParentSource);
                    required.Add(relation.ChildSource);
                    break;
                case string expression:
                    strings.Add(expression);
                    break;
            }
        }
        foreach (var name in names)
        {
            string escaped = Regex.Escape(name);
            string pattern = $"(?:Fields[!.]){escaped}[!.]|['\"]{escaped}['\"]";
            if (strings.Any(s => Regex.IsMatch(s, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)))
            {
                required.Add(name);
            }
        }

        void AddRegion(string? binding)
        {
            var source = names.Contains(binding, StringComparer.OrdinalIgnoreCase) ? binding : regionDefault;
            if (source is not null) required.Add(source);
        }
    }
}
