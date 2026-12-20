using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Layout;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Components;

public partial class StyleManagerDialog
{
    [Parameter, EditorRequired] public DesignerState State { get; set; } = null!;
    [Parameter] public EventCallback OnClose { get; set; }

    private ReportStyleEditor _editor = null!;
    private ReportDefinition _original = null!;
    private string? _selected;
    private string? _operation;
    private string? _error;
    private Style? _capture;
    private string _filter = "";
    private NamedStyleResolver _resolver = null!;
    private string _name = "";
    private string _replacement = "";
    private string[] _names = [];
    private string[] _bases = [];
    private IReadOnlyList<StyleUsage> _uses = [];
    private Style Current => _editor.Definition.NamedStyles[_selected!];
    private Style Effective => _resolver.Resolve(Current);
    private IEnumerable<string> Matches => _names.Where(name =>
        name.Contains(_filter.Trim(), StringComparison.OrdinalIgnoreCase));
    private bool Changed => _original != _editor.Definition;

    protected override void OnInitialized()
    {
        _original = State.Report.Build();
        _editor = new(_original);
        if (State.SelectedElements.Count == 1 && State.SelectedElement is { } item)
        {
            _capture = State.Report.DesignColors(item) with { BasedOn = null };
        }
        Select(State.SelectedElement?.BasedOn is { } name && _original.NamedStyles.ContainsKey(name) ? name : null);
    }

    private void Select(string? name)
    {
        _resolver = new(_editor.Definition.NamedStyles, _ => { });
        _filter = "";
        _names = _editor.Definition.NamedStyles.Keys.Order(StringComparer.Ordinal).ToArray();
        _selected = name ?? _names.FirstOrDefault();
        _bases = _names.Where(key => !_editor.DependsOn(key, _selected!)).ToArray();
        _uses = _selected is null ? [] : _editor.FindUses(_selected);
        Start(null);
    }

    private void Start(string? operation)
    {
        _operation = operation;
        _error = null;
        _replacement = "";
        _name = operation switch
        {
            "Rename" => _selected!,
            "Duplicate" => $"{_selected} {T("Style copy")}",
            "From selection" => State.SelectedElement?.Name ?? "",
            _ => ""
        };
    }

    private void Confirm()
    {
        var name = _name.Trim();
        if (_operation != "Delete" && (name.Length == 0 || _names.Contains(name)))
        {
            _error = T("Enter a unique style name.");
            return;
        }
        try
        {
            switch (_operation)
            {
                case "From selection": _editor.Set(name, _capture!); break;
                case "New style": _editor.Set(name, Style.Default); break;
                case "Rename": _editor.Rename(_selected!, name); break;
                case "Duplicate": _editor.Duplicate(_selected!, name); break;
                case "Delete":
                    if (_replacement.Length == 0)
                        _editor.Remove(_selected!);
                    else
                        _editor.Replace(_selected!, _replacement);
                    Select(_replacement.Length == 0 ? null : _replacement);
                    return;
            }
            Select(name);
        }
        catch (InvalidOperationException)
        {
            _error = T("Check the style inheritance chain.");
        }
    }

    private void Change(Style value)
    {
        try
        {
            _editor.Set(_selected!, value);
            _resolver = new(_editor.Definition.NamedStyles);
            _error = null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            _error = T("Check the style inheritance chain.");
        }
    }

    private static readonly (StyleReset Property, string Label)[] Properties =
    [
        (StyleReset.Font, "Font"), (StyleReset.ForeColor, "Text color"),
        (StyleReset.BackgroundColor, "Background color"), (StyleReset.BackgroundImage, "Background image"),
        (StyleReset.Border, "Border"), (StyleReset.Padding, "Padding"), (StyleReset.Format, "Format"),
        (StyleReset.HorizontalAlignment, "Horizontal alignment"), (StyleReset.VerticalAlignment, "Vertical alignment"),
        (StyleReset.WordWrap, "Word wrap")
    ];

    private static TEnum? Alignment<TEnum>(ChangeEventArgs e) where TEnum : struct, Enum
        => Enum.TryParse<TEnum>(e.Value?.ToString(), out var value) ? value : null;

    private async Task ApplyAsync(string? id = null)
    {
        if (Changed)
            State.History.Push(State.Report.StyleCommand(_editor.Definition));
        if (id is not null && State.Report.AllElements().FirstOrDefault(item => item.Id == id) is { } element)
            State.SelectMany([element]);
        await OnClose.InvokeAsync();
    }
}
