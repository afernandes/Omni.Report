using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Reporting.Designer.Blazor.Services;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Formatting.Colors;

public partial class ColorPicker
{
    [Inject] private IJSRuntime Js { get; set; } = default!;
    [CascadingParameter] private DesignerResources? Resources { get; set; }
    [Parameter] public string? Id { get; set; }
    [Parameter, EditorRequired] public string Label { get; set; } = "";
    [Parameter] public Color? Value { get; set; }
    [Parameter] public EventCallback<Color?> ValueChanged { get; set; }
    [Parameter] public string Target { get; set; } = "";
    [Parameter] public bool Mixed { get; set; }
    [Parameter] public bool Compact { get; set; }
    [Parameter] public bool Split { get; set; }
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public bool Clearable { get; set; }
    [Parameter] public bool AllowGradient { get; set; }
    [Parameter] public Color? End { get; set; }
    [Parameter] public int Angle { get; set; }
    [Parameter] public BackgroundGradientType Direction { get; set; }
    [Parameter] public EventCallback<(Color Start, Color End, BackgroundGradientType Direction, int Angle)> FillChanged { get; set; }

    private ElementReference _host;
    private ReportPalette? Palette => Resources?.Palette;
    private Color? Effective => Value ?? (Target switch
    {
        "text" => Resources?.SelectionColors()?.ForeColor,
        "background" => Resources?.SelectionColors()?.BackgroundColor,
        "end" => Resources?.SelectionColors()?.BackgroundGradientEndColor,
        _ => null
    });
    private Color? Last => Resources?.LastColors.TryGetValue(Target, out var last) == true ? last : Mixed ? null : Effective;
    private string Caption => Mixed ? T("Mixed values") : Effective switch
    {
        { SemanticKey: { } key } => "@" + key,
        { } color => ColorHexUtil.ToRgbHex(color),
        null => T("Unset")
    };
    private string Description => !Mixed && Effective is { } color
        ? $"{Label} · {Format(color)}" + (Value is null ? $" · {T("Inherited")}" : "")
        : $"{Label} · {Caption}";
    private string RepeatLabel => Last is { } color ? $"{T("Reapply")} · {Label} · {Format(color)}" : Label;
    private string Format(Color source)
    {
        var color = source.Resolve(Palette);
        var prefix = source.SemanticKey is { } key
            ? $"@{key} · " + (Palette?.Colors.ContainsKey(key) == true ? "" : T("Fallback") + " · ")
            : "";
        return prefix + ColorHexUtil.ToRgbHex(color) +
            (color.A == 255 ? "" : $" {Math.Round(color.A * 100d / 255, 1):0.#}%");
    }

    private Task RepeatAsync() => Last is { } color ? ApplyAsync(color) : OpenAsync();

    private async Task ApplyAsync(Color? value)
    {
        if (Disabled || value is null && !Clearable) return;
        await ValueChanged.InvokeAsync(value);
        if (value is { } color && Resources is not null)
        {
            if (Target.Length > 0) Resources.LastColors[Target] = color;
            await Resources.RememberAsync(color);
        }
    }

    private async Task CommitAsync(ChangeEventArgs args)
    {
        if (Disabled || args.Value is not string raw) return;
        if (raw.Length == 0)
        {
            await ApplyAsync(null);
            return;
        }
        var parts = raw.Split('|');
        if (ColorCssConverter.Parse(parts[0]) is not { } start) return;
        if (parts.Length == 1)
        {
            await ApplyAsync(start);
        }
        else if (parts.Length is 3 or 4 && AllowGradient && ColorCssConverter.Parse(parts[1]) is { } end &&
                 Enum.TryParse<BackgroundGradientType>(parts[2], out var direction) && Enum.IsDefined(direction))
        {
            var angle = 0;
            if (parts.Length == 4 && (!int.TryParse(parts[3], out angle) || angle is < 0 or > 359)) return;
            await FillChanged.InvokeAsync((start, end, direction, angle));
            if (Resources is null) return;
            if (direction != BackgroundGradientType.None) await Resources.RememberAsync(end);
            Resources.LastColors[Target] = start;
            await Resources.RememberAsync(start);
        }
    }

    private async Task OpenAsync()
    {
        var groups = new List<object>();
        object Entry(Color color, string? label = null) => new
        {
            value = color.Resolve(Palette).ToHex(),
            name = color.SemanticKey is { } key ? "@" + key : label ?? "",
            reference = color.SemanticKey is null ? null : color.ToDefinition()
        };
        if (Palette is { Colors.Count: > 0 })
        {
            groups.Add(new
            {
                name = T("Theme colors"),
                semantic = true,
                entries = Palette.Colors.Select(pair => Entry(Color.Semantic(pair.Key, pair.Value)))
            });
        }
        void Add(string name, IEnumerable<Color> colors)
        {
            var entries = colors.Distinct().Select(c => Entry(c)).ToArray();
            if (entries.Length > 0) groups.Add(new { name, entries });
        }
        if (Resources is not null)
        {
            Add(T("Recent colors"), Resources.RecentColors);
            Add(T("In this report"), Resources.UsedColors());
            Add(T("Application colors"), Resources.HostColors);
            foreach (var palette in Resources.ColorOptions.Palettes)
                groups.Add(new { name = palette.Name, entries = palette.Colors.Select(c => Entry(c.Value, c.Key)) });
        }
        await Js.InvokeVoidAsync("omniDesigner.openColorPicker", _host, new
        {
            groups, label = Label, value = Effective?.Resolve(Palette).ToHex(), target = Target, mixed = Mixed,
            gradient = AllowGradient, end = End?.Resolve(Palette).ToHex(), direction = Direction.ToString(),
            angle = Angle, angleLabel = T("Angle (°)"),
            source = Effective?.ToDefinition(), endSource = End?.ToDefinition(),
            clear = Clearable ? T(Target is "band" or "fill" || AllowGradient ? "No fill" : "Clear") : null,
            standard = T("Standard colors"), custom = T("Custom color"), apply = T("Apply"), cancel = T("Cancel"),
            opacity = T("Opacity"), previous = T("Previous color"), next = T("New color"),
            sample = T("Pick from screen"), copy = T("Copy HEX"), hue = T("Hue"), saturation = T("Saturation"),
            brightness = T("Brightness"), invalid = T("Invalid color"), fill = T("Gradient"),
            directions = new[] { T("Solid"), T("Left to right"), T("Top to bottom"), T("Center"), T("Diagonal left"), T("Diagonal right"),
                T("Angled"), T("Reflected"), T("Split") },
            startLabel = T("Start color"), endLabel = T("End color")
        });
    }
}
