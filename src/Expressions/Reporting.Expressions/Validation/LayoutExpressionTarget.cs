using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;

namespace Reporting.Expressions;

/// <summary>A property owner with its actual row source and its name in diagnostics.</summary>
public sealed record LayoutExpressionTarget(object Owner, string Name, string? Source, string? Band = null, int GroupCount = int.MaxValue)
{
    /// <summary>True when a rule runs against an aggregated matrix value.</summary>
    public bool IsMeasure { get; init; }

    internal EquatableDictionary<string, string> Bindings => Owner switch
    {
        IBand band => band.PropertyExpressions,
        SubDetailBand sub => sub.PropertyExpressions,
        ReportElement element => element.PropertyExpressions,
        _ => default
    };

    /// <summary>Enumerates this report's owners. An embedded report has its own parameter and field scope.</summary>
    public static IEnumerable<LayoutExpressionTarget> Enumerate(ReportDefinition report)
    {
        var master = report.Detail.DataSetName;
        var relations = report.DataSources.SelectMany(source => source.Relations).ToArray();
        foreach (var band in Bands())
        {
            yield return band;
            var elements = band.Owner switch
            {
                GroupBand => default,
                IBand item => item.Elements,
                SubDetailBand sub => sub.Elements,
                _ => default
            };
            var pending = new Stack<(ReportElement Element, string? Source, bool Measure)>(elements.Reverse().Select(e => (e, band.Source, false)));
            while (pending.TryPop(out var entry))
            {
                var (element, source, measure) = entry;
                yield return new(element, element.Name ?? element.Id, source, band.Name, band.GroupCount) { IsMeasure = measure };
                if (element is RectangleElement rectangle)
                {
                    foreach (var child in rectangle.Children.Reverse()) pending.Push((child, source, false));
                }
                if (element is TablixElement matrix)
                {
                    var cellSource = matrix.DataSetName ?? matrix.ResolveMasterRelation(report)?.ChildSource ?? source;
                    var measures = matrix.RowGroups.Count > 0 && matrix.ColumnGroups.Count > 0
                        ? matrix.GetMeasureCells().ToHashSet(ReferenceEqualityComparer.Instance) : null;
                    foreach (var cell in matrix.Cells.Reverse())
                    {
                        if (cell.Content is { } child) pending.Push((child, cellSource, measures?.Contains(cell) == true));
                    }
                }
            }
        }

        IEnumerable<LayoutExpressionTarget> Bands()
        {
            if (report.ReportHeader is { } rh) yield return new(rh, "ReportHeader", master, GroupCount: 0);
            if (report.PageHeader is { } ph) yield return new(ph, "PageHeader", master);
            for (int i = 0; i < report.Groups.Count; i++)
            {
                var group = report.Groups[i];
                yield return new(group, $"Group[{group.Name}]", master, GroupCount: i + 1);
                if (group.Header is { } header) yield return new(header, $"GroupHeader[{group.Name}]", master, GroupCount: i + 1);
            }
            yield return new(report.Detail, "Detail", master);
            foreach (var sub in report.Detail.SubDetails)
            {
                var source = relations.FirstOrDefault(r => r.ParentSource == master && r.Name == sub.DataMember)?.ChildSource ?? sub.DataMember;
                var name = $"SubDetail[{sub.Name}]";
                if (sub.Header is { } header) yield return new(header, name + ".Header", source);
                yield return new(sub, name, source);
                if (sub.Footer is { } footer) yield return new(footer, name + ".Footer", source);
            }
            for (int i = report.Groups.Count - 1; i >= 0; i--)
            {
                var group = report.Groups[i];
                if (group.Footer is { } footer) yield return new(footer, $"GroupFooter[{group.Name}]", master, GroupCount: i + 1);
            }
            if (report.PageFooter is { } pf) yield return new(pf, "PageFooter", master);
            if (report.ReportFooter is { } rf) yield return new(rf, "ReportFooter", master, GroupCount: 0);
        }
    }
}
