using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Metadata;

namespace Reporting.Designer.Blazor.Features.Formatting;

internal sealed class PropertySelection
{
    private readonly IReadOnlyList<ElementViewModel> _items;
    private readonly ReportDefinitionViewModel _report;
    private readonly CommandHistory? _history;
    private readonly ReportElement[] _models;

    public PropertySelection(IReadOnlyList<ElementViewModel> items, ReportDefinitionViewModel report, CommandHistory? history)
    {
        _items = items;
        _report = report;
        _history = history;
        _models = items.Select(item => item.ToElement()).ToArray();
    }

    public ReportElement First => _models[0];

    public IEnumerable<PropertyGridDescriptor> CommonProperties()
    {
        var owners = _models.Select(model => model.GetType()).Distinct().ToArray();
        if (owners.Length == 0) return [];
        var shared = PropertyGridDescriptors.For(owners[0])
            .Where(d => owners.Skip(1).All(type => PropertyGridDescriptors.For(type)
                .Any(other => other.Path == d.Path && other.Type == d.Type)));
        string[] paths = _items.FirstOrDefault()?.CellOwner is null
            ? ["Bounds.X", "Bounds.Y", "Bounds.Width", "Bounds.Height", "Visible"]
            : ["Visible"];
        return shared.Concat(paths
            .Select(path => PropertyGridDescriptors.ForPath(owners[0], path) with
            {
                Category = path == "Visible" ? "Behavior" : "Layout"
            })).DistinctBy(d => d.Path);
    }

    public bool IsMixed(PropertyGridDescriptor d) => _models.Skip(1).Any(model =>
        !Equals(d.Get(First), Descriptor(model, d).Get(model)) ||
        First.PropertyExpressions.GetValueOrDefault(d.Path) != model.PropertyExpressions.GetValueOrDefault(d.Path));

    public bool IsBound(PropertyGridDescriptor d) => _items.Any(item => SelectionEdit.IsBound(item, d.Path));

    public bool HasExpression(string path) => _items.Any(item => item.GetPropertyExpression(path) is not null);

    public bool Changed(PropertyGridDescriptor d) => IsBound(d) || _models.Any(model =>
    {
        var descriptor = Descriptor(model, d);
        return descriptor.HasDefault && !Equals(descriptor.Get(model), descriptor.DefaultValue);
    });

    private static PropertyGridDescriptor Descriptor(ReportElement model, PropertyGridDescriptor d) =>
        PropertyGridDescriptors.ForPath(model.GetType(), d.Path);

    public bool Set(PropertyGridDescriptor property, object? value)
    {
        if (property.Path is "Bounds.Width" or "Bounds.Height" && value is Unit length && length.ToMm() <= 0)
            return false;
        return SelectionEdit.Apply(_items, _history, "Edit properties", draft =>
        {
            if (property.Path.StartsWith("Bounds.", StringComparison.Ordinal) && value is Unit unit)
            {
                BandDesignArea.EditProperty(_report, draft, property.Path[7..], unit, _items.First(item => item.Id == draft.Id));
                return;
            }
            draft.ApplyMetaSet(Descriptor(draft.ToElement(), property), value);
        }, property.Path);
    }

    public bool Reset(IEnumerable<PropertyGridDescriptor> properties)
    {
        var list = properties.ToArray();
        return SelectionEdit.Apply(_items, _history, "Reset properties", draft =>
        {
            foreach (var property in list)
            {
                var d = Descriptor(draft.ToElement(), property);
                if (!d.HasDefault || d.Path is "Bounds.Width" or "Bounds.Height") continue;
                draft.ApplyMetaSet(d, d.DefaultValue);
            }
        }, list.Select(d => d.Path).ToArray());
    }

    public void RemoveBinding(string path) =>
        SelectionEdit.Apply(_items, _history, "Remove expression", draft => draft.SetPropertyExpression(path, null));
}
