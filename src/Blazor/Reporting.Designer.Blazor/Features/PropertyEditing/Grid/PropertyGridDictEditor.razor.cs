using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Reporting;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Styling;
using Reporting.Designer.Blazor;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.Icons;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Printing;
using Reporting.Designer.Blazor.Services;
namespace Reporting.Designer.Blazor.Components;

public partial class PropertyGridDictEditor
{
    protected override ElementViewModel? EditedElement => Element;
    [Parameter] public ElementViewModel? Element { get; set; }
    [Parameter] public Reporting.Designer.Blazor.PropertyEditing.PropertyEditorContext? EditorContext { get; set; }
    private object? CurrentValue => EditorContext is null ? Element?.GetMetaValue(Descriptor) : EditorContext.Value;
    [Parameter, EditorRequired] public PropertyGridDescriptor Descriptor { get; set; } = default!;

    private readonly List<PropertyGridDictRow> _rows = new();
    private ElementViewModel? _seededElement;
    private string? _seededPath;
    private object? _seededValue;

    // Seed the local rows once per (element, descriptor) — NOT on our own commits, which keep the same
    // Element reference. That keeps the visible order stable and independent of the dict's hash order.
    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_seededElement, Element) && _seededPath == Descriptor.Path && Equals(_seededValue, CurrentValue))
        {
            return;
        }
        _seededElement = Element;
        _seededPath = Descriptor.Path;
        _seededValue = CurrentValue;
        _rows.Clear();
        var entries = CurrentValue as IEnumerable<KeyValuePair<string, string>>;
        if (entries is not null)
        {
            foreach (var kv in entries)
            {
                _rows.Add(new PropertyGridDictRow { Key = kv.Key, Value = kv.Value });
            }
        }
    }

    private Task EditKey(PropertyGridDictRow row, string key)
    {
        row.Key = key;
        return Commit();
    }

    private Task EditValue(PropertyGridDictRow row, string val)
    {
        row.Value = val;
        return Commit();
    }

    private Task AddRow()
    {
        var key = "param";
        var n = 1;
        while (_rows.Any(r => r.Key == key))
        {
            key = $"param{++n}";
        }
        _rows.Add(new PropertyGridDictRow { Key = key });
        return Commit();
    }

    private Task RemoveRow(PropertyGridDictRow row)
    {
        _rows.Remove(row);
        return Commit();
    }

    private Task Commit()
    {
        var dict = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var r in _rows)
        {
            if (!string.IsNullOrEmpty(r.Key))
            {
                dict[r.Key] = r.Value; // empty keys stay as rows but aren't persisted; last wins on a transient collision
            }
        }
        _seededValue = new EquatableDictionary<string, string>(dict);
        if (EditorContext is not null) return EditorContext.SetValueAsync(_seededValue);
        Element!.ApplyMetaSet(Descriptor, _seededValue);
        return Task.CompletedTask;
    }

}
