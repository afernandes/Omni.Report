using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.PropertyEditing;
using Reporting.Designer.Blazor.Services;
using Reporting.Elements;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Components;

public partial class RuleAppearance
{
    [Parameter, EditorRequired] public Style Value { get; set; } = Style.Default;
    [Parameter] public EventCallback<Style> ValueChanged { get; set; }
    [Parameter] public bool TextOptions { get; set; } = true;
    [Parameter] public IReadOnlyList<string> Names { get; set; } = [];

    private static readonly (FontStyle Flag, string Label)[] Flags =
    [
        (FontStyle.Bold, "Bold"), (FontStyle.Italic, "Italic"),
        (FontStyle.Underline, "Underline"), (FontStyle.Strikeout, "Strikethrough")
    ];

    private BorderEdges _edge = BorderEdges.All;
    private Font Typeface => Value.Font ?? Font.Default;
    private bool Has(FontParts part) => Value.Font is not null && Value.FontParts.HasFlag(part);
    private Task Change(Style style) => ValueChanged.InvokeAsync(style);

    private Task SetAngle(string? input) => int.TryParse(input, out var angle)
        ? Change(Value with { BackgroundGradientAngle = Math.Clamp(angle, 0, 359) })
        : Task.CompletedTask;

    private Task SetFlag(FontStyle flag, string? mode)
    {
        if (mode is "on" or "off") return Change(Value.WithFontStyle(flag, mode == "on"));
        var remaining = Value.FontParts & ~(FontParts)flag;
        return Change(remaining == FontParts.None ? Value.Inherit(StyleReset.Font)
            : Value with { FontParts = remaining, Font = Typeface.WithStyle(Typeface.Style & ~flag) });
    }

    private PropertyEditorContext BorderContext
    {
        get
        {
            var border = Value.Border;
            var side = _edge switch
            {
                BorderEdges.Top => border?.Top,
                BorderEdges.Right => border?.Right,
                BorderEdges.Bottom => border?.Bottom,
                BorderEdges.Left => border?.Left,
                _ => null
            };
            return new(PropertyGridDescriptors.ForPath(typeof(TextBoxElement), "Style.Border"),
                side is null ? border : Border.Uniform(side), T("Border"),
                EventCallback.Factory.Create<object?>(this, value => Change(Value.WithBorder(value as Border ?? Border.None, _edge))));
        }
    }
}
