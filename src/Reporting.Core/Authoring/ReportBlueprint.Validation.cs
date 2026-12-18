using Reporting.Data;
using Reporting.Paper;

namespace Reporting.Authoring;

public sealed partial record ReportBlueprint
{
    private PageSetup EffectivePage => Template == ReportTemplate.Thermal
        ? Page.IsContinuous ? Page : new PageSetup(PaperSize.Thermal80, Margins: Geometry.Thickness.Uniform(Mm(3)))
        : Page;

    /// <summary>Suggests initial choices without reading rows or assuming that the last field is a measure.</summary>
    public static ReportBlueprint Suggest(string name, ReportTemplate template, PageSetup page, DataSourceDefinition source)
    {
        if (template == ReportTemplate.Blank) return new(name, template, page);
        var fields = BlueprintField.From(source);
        var measure = template is ReportTemplate.Invoice or ReportTemplate.Matrix
            ? fields.LastOrDefault(field => field.IsNumeric) : null;
        var dimensions = fields.Where(field => field != measure).OrderBy(field => field.IsNumeric).ToArray();
        return new(name, template, page, source.Name, fields.Take(6).Select(f => f.Name).ToArray(),
            template is ReportTemplate.Matrix or ReportTemplate.Grouped ? dimensions.FirstOrDefault()?.Name : null,
            template == ReportTemplate.Matrix ? dimensions.ElementAtOrDefault(1)?.Name : null,
            measure?.Name, Relation: template == ReportTemplate.MasterDetail ? source.Relations.FirstOrDefault()?.Name : null);
    }

    /// <summary>Checks the selected options against metadata without reading records.</summary>
    public IReadOnlyList<BlueprintIssue> Validate(IEnumerable<DataSourceDefinition> schema)
    {
        var sources = schema.ToArray();
        var issues = new List<BlueprintIssue>();
        if (string.IsNullOrWhiteSpace(Name))
        {
            issues.Add(new("name.required", nameof(Name), "Enter a report name."));
        }
        var page = EffectivePage;
        if (page.Columns < 1 || page.GetColumnWidth().Mils <= 0 || (!page.IsContinuous && page.ContentHeight.Mils <= 0))
        {
            issues.Add(new("page.invalid", nameof(Page), "Review margins and columns."));
        }
        if (Template == ReportTemplate.Blank) return issues;

        var source = sources.FirstOrDefault(d => d.Name == Source);
        if (source is null)
        {
            issues.Add(new("source.required", nameof(Source), "Select a data source."));
            return issues;
        }

        var catalog = BlueprintField.From(source).ToDictionary(field => field.Name);
        ValidateList(issues, catalog, page.GetColumnWidth());
        if (IsBusinessDocument) ValidateBusinessDocument(issues, page, catalog);
        var fields = Fields?.Distinct().ToArray() ?? [];
        if (Template != ReportTemplate.Matrix && (fields.Length == 0 || fields.Any(field => !catalog.ContainsKey(field))))
        {
            issues.Add(new("fields.invalid", nameof(Fields), "Choose valid fields."));
        }
        if (Template == ReportTemplate.Grouped && (Group is null || !catalog.ContainsKey(Group)))
        {
            issues.Add(new("group.required", nameof(Group), "Choose a group field."));
        }
        if (Sort is not null && !catalog.ContainsKey(Sort))
        {
            issues.Add(new("sort.invalid", nameof(Sort), "Choose a valid sort field."));
        }
        if (Template == ReportTemplate.Matrix)
        {
            ValidateMatrix(issues, sources, source, catalog);
            return issues;
        }
        if (Template == ReportTemplate.Labels)
        {
            if (page.Labels is not { } labels || labels.Height < LabelContentHeight(fields.Length) ||
                labels.Height > page.ContentHeight || labels.RowSpacing.Mils < 0 || page.ColumnSpacing.Mils < 0 ||
                page.Columns > 50)
            {
                issues.Add(new("labels.invalid", nameof(Page), "Adjust label height or select fewer fields."));
            }
        }
        else if (!IsLinkedInvoice && Total is not null && catalog.TryGetValue(Total, out var measure))
        {
            if (!Count && !measure.IsNumeric && !(measure.IsUnknown && ConfirmNumeric))
            {
                issues.Add(measure.IsUnknown
                    ? new("measure.unknown", nameof(Total), "Confirm the numeric type of {0} before summing.", Total)
                    : new("measure.numeric", nameof(Total), "Choose a numeric field for Sum or use Count for {0}.", Total));
            }
        }
        else if (!IsLinkedInvoice && (Total is not null || Template == ReportTemplate.Invoice))
        {
            issues.Add(new("measure.required", nameof(Total), "Choose a measure and an aggregation."));
        }

        if (Template == ReportTemplate.MasterDetail || IsLinkedInvoice)
        {
            var link = source.Relations.FirstOrDefault(r => r.Name == Relation && r.ParentSource == source.Name);
            var child = sources.FirstOrDefault(s => s.Name == link?.ChildSource);
            if (link is null || child is null || BlueprintField.From(child).Count == 0 || !catalog.ContainsKey(link.ParentField)
                || !BlueprintField.From(child).Any(f => f.Name == link.ChildField))
            {
                issues.Add(new("relation.invalid", nameof(Relation), "Choose a child relation."));
            }
            else if (ChildColumns is { Count: 0 } || ChildColumns is null && child.Fields.Count == 0)
            {
                issues.Add(new("child.required", nameof(ChildColumns), "Select at least one child field."));
            }
            else if (ChildColumns is not null)
            {
                var items = BlueprintField.From(child).ToDictionary(f => f.Name);
                CheckColumns(ChildColumns, items, page.GetColumnWidth(), nameof(ChildColumns), issues);
                if (IsLinkedInvoice && (Total is null || !items.TryGetValue(Total, out var amount) ||
                    !(amount.IsNumeric || amount.IsUnknown && ConfirmNumeric)))
                {
                    issues.Add(new("invoice.amount", nameof(ChildColumns), "Choose a numeric item amount for the invoice total."));
                }
            }
        }
        return issues;
    }
}
