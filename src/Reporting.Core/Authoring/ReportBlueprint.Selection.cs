using Reporting.Data;

namespace Reporting.Authoring;

public sealed partial record ReportBlueprint
{
    /// <summary>Retains compatible selections. A removed measure must be chosen again explicitly.</summary>
    public ReportBlueprint Retarget(DataSourceDefinition source, ReportTemplate template, out bool choicesRemoved)
    {
        var defaults = Suggest(Name, template, Page, source);
        if (template == ReportTemplate.Blank || Source is null)
        {
            choicesRemoved = Source is not null;
            return defaults;
        }

        var changed = source.Name != Source;
        var catalog = BlueprintField.From(source).ToDictionary(field => field.Name);
        bool Exists(string? name) => name is not null && catalog.ContainsKey(name);
        var selected = Fields?.Where(Exists).ToArray() ?? [];
        var total = Total is null ? defaults.Total : Total;
        if (template == ReportTemplate.Labels || total is not null &&
            (!catalog.TryGetValue(total, out var field) || changed && !Count && !field.IsNumeric))
        {
            total = null;
        }
        var group = template is ReportTemplate.Grouped or ReportTemplate.Matrix && Exists(Group) ? Group : defaults.Group;
        var column = template == ReportTemplate.Matrix && Exists(Column) ? Column : defaults.Column;
        var relation = template == ReportTemplate.MasterDetail && source.Relations.Any(r => r.Name == Relation)
            ? Relation : defaults.Relation;
        var matrix = template == ReportTemplate.Matrix;
        var keepMaster = matrix && !changed && MasterSource is not null;
        if (keepMaster) relation = Relation;
        choicesRemoved = selected.Length < (Fields?.Count ?? 0) || Total is not null && Total != total
            || Group is not null && Group != group || Column is not null && Column != column
            || Relation is not null && Relation != relation || Sort is not null && !Exists(Sort)
            || changed && !string.IsNullOrWhiteSpace(Filter);
        var list = template is ReportTemplate.Tabular or ReportTemplate.Grouped or ReportTemplate.MasterDetail;
        var levels = list ? GroupKeys.Where(k => Exists(k.Field)).ToArray() : [];
        var order = list ? SortKeys.Where(k => Exists(k.Field)).ToArray() : [];
        choicesRemoved |= levels.Length != GroupKeys.Count || order.Length != SortKeys.Count
            || ChildColumns is not null && (changed || Relation != relation);
        var rows = matrix ? MatrixRows?.Where(k => Exists(k.Field)).ToArray() : null;
        var axes = matrix ? MatrixColumns?.Where(k => Exists(k.Field)).ToArray() : null;
        var values = matrix ? Measures?.Where(value => value.Field is null || Exists(value.Field) &&
            (!changed || value.Aggregation == Elements.TablixAggregation.Count || catalog[value.Field].IsNumeric))
            .Select(value => changed ? value with { ConfirmNumeric = false } : value).ToArray() : null;
        choicesRemoved |= rows?.Length != MatrixRows?.Count || axes?.Length != MatrixColumns?.Count ||
            values?.Length != Measures?.Count || !keepMaster && MasterSource is not null;
        return this with
        {
            MatrixRows = rows,
            MatrixColumns = axes,
            Measures = values,
            MasterSource = keepMaster ? MasterSource : null,
            MasterCaption = keepMaster ? MasterCaption : null,
            Columns = list && selected.Length > 0 ? Columns.Where(c => Exists(c.Field)).ToArray() : [],
            ChildColumns = !changed && Relation == relation ? ChildColumns : null,
            GroupKeys = levels,
            SortKeys = order,
            CountRows = list && CountRows,
            Source = source.Name,
            Template = template,
            Fields = changed && selected.Length == 0 ? defaults.Fields : selected,
            Group = levels.FirstOrDefault()?.Field ?? group,
            Column = column,
            Relation = relation,
            Total = total,
            Count = total is not null && Count,
            ConfirmNumeric = !changed && total == Total && ConfirmNumeric,
            Filter = changed ? null : Filter,
            Sort = Exists(Sort) ? Sort : null,
            Descending = Exists(Sort) && Descending
        };
    }
}
