using Reporting.Authoring;
using Reporting.Data;
using Reporting.Paper;

namespace Reporting.Designer.Blazor.Features.Creation;

internal sealed class WizardDataSelection
{
    public DataSourceDefinition? Source { get; private set; }
    public List<BlueprintField> Fields { get; private set; } = [];
    public HashSet<string> Selected { get; } = [];
    public string? Group { get; set; }
    public string? Column { get; set; }
    public bool ConfirmNumeric { get; set; }
    private string? _total;
    public string? Total
    {
        get => _total;
        set
        {
            if (_total != value) ConfirmNumeric = false;
            _total = value;
        }
    }
    public string? Relation { get; set; }
    public string? Sort { get; set; }
    public bool Descending { get; set; }
    public bool Count { get; set; }
    public string? Filter { get; set; }
    public bool ChoicesRemoved { get; private set; }
    public string Search { get; set; } = "";
    public BlueprintField? Measure => Fields.FirstOrDefault(field => field.Name == Total);
    public string[] OrderedFields => Fields.Where(field => Selected.Contains(field.Name)).Select(field => field.Name).ToArray();

    private ReportTemplate _template;

    public void Select(DataSourceDefinition source, ReportTemplate template)
    {
        if (Source == source && _template == template) return;
        var current = new ReportBlueprint("", _template, PageSetup.A4Portrait, Source?.Name, OrderedFields,
            Group, Column, Total, Filter, Sort, Descending, Relation, Count: Count, ConfirmNumeric: ConfirmNumeric);
        var next = current.Retarget(source, template, out var removed);
        ChoicesRemoved = removed;
        _template = template;
        var fields = BlueprintField.From(source).ToDictionary(f => f.Name);
        var compatible = Fields.Where(f => fields.ContainsKey(f.Name)).Select(f => fields[f.Name]).ToList();
        Fields = compatible.Concat(fields.Values.Except(compatible)).ToList();
        Selected.Clear();
        Selected.UnionWith(next.Fields ?? []);
        Group = next.Group;
        Column = next.Column;
        Total = next.Total;
        Count = next.Count;
        ConfirmNumeric = next.ConfirmNumeric;
        Filter = next.Filter;
        Sort = next.Sort;
        Descending = next.Descending;
        Relation = next.Relation;
        Source = source;
        Search = "";
    }

    public bool Matches(BlueprintField field) => field.Caption.Contains(Search.Trim(), StringComparison.CurrentCultureIgnoreCase)
        || field.Name.Contains(Search.Trim(), StringComparison.OrdinalIgnoreCase);

    public void Move(BlueprintField field, int offset)
    {
        var index = Fields.IndexOf(field);
        var target = index + offset;
        if (index < 0 || target < 0 || target >= Fields.Count) return;
        (Fields[index], Fields[target]) = (Fields[target], Fields[index]);
    }
}
