using Reporting.Authoring;
using Reporting.Data;

namespace Reporting.Designer.Blazor.Features.Creation;

internal sealed class WizardListOptions
{
    public Dictionary<string, BlueprintColumn> Master { get; } = [];
    public Dictionary<string, BlueprintColumn> Items { get; } = [];
    public List<BlueprintKey> Groups { get; } = [];
    public List<BlueprintKey> Sorts { get; } = [];
    public List<BlueprintField> ChildFields { get; } = [];
    public string? Link { get; private set; }
    public bool CountRows { get; set; }
    public bool Subtotals { get; set; } = true;
    public bool GrandTotal { get; set; } = true;
    private string? _source;
    private string? _relation;

    public void Select(WizardDataSelection data, ReportDefinition schema, ReportTemplate template)
    {
        if (data.Source is null) return;
        if (_source != data.Source.Name)
        {
            _source = data.Source.Name;
            _relation = null;
            Groups.RemoveAll(key => !data.Fields.Any(field => field.Name == key.Field));
            Sorts.RemoveAll(key => !data.Fields.Any(field => field.Name == key.Field));
            foreach (var name in Master.Keys.Where(name => !data.Fields.Any(field => field.Name == name)).ToArray())
                Master.Remove(name);
        }
        if (template == ReportTemplate.Grouped && Groups.Count == 0 && data.Group is not null)
            Groups.Add(new(data.Group));
        if (template is not (ReportTemplate.MasterDetail or ReportTemplate.Invoice) || _relation == data.Relation && Link is not null) return;
        _relation = data.Relation;
        Link = null;
        Items.Clear();
        ChildFields.Clear();
        var relation = data.Source.Relations.FirstOrDefault(link => link.Name == _relation && link.ParentSource == data.Source.Name);
        if (relation is null || schema.DataSources.FirstOrDefault(s => s.Name == relation.ChildSource) is not { } child) return;
        Link = $"{relation.ParentSource}.{relation.ParentField} → {child.Name}.{relation.ChildField}";
        ChildFields.AddRange(BlueprintField.From(child));
        foreach (var field in ChildFields.Where(f => f.Name != relation.ChildField))
            Items.Add(field.Name, new(field.Name));
    }

    public ReportBlueprint Apply(ReportBlueprint plan, WizardDataSelection data)
    {
        var result = plan.WithColumns(data.OrderedFields.Select(name => Master.GetValueOrDefault(name) ?? new BlueprintColumn(name)).ToArray())
            .GroupBy(Groups.ToArray()).OrderBy(Sorts.ToArray());
        if (plan.Template == ReportTemplate.MasterDetail)
            result = result.WithItems(data.Relation ?? "", ChildFields.Where(f => Items.ContainsKey(f.Name)).Select(f => Items[f.Name]).ToArray());
        return CountRows ? result.WithRowCount(Subtotals, GrandTotal)
            : result with { GrandTotal = GrandTotal, Subtotals = Subtotals };
    }
}
