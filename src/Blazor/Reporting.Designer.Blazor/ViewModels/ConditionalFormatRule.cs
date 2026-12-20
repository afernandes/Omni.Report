using Reporting.Styling;

namespace Reporting.Designer.Blazor.ViewModels;

/// <summary>Edits individual rule properties while preserving the complete style declaration.</summary>
public sealed class ConditionalFormatRule : Notifying
{
    private string _condition = "Fields.Total > 1000";
    public string Condition { get => _condition; set => Set(ref _condition, value); }

    private bool _enabled = true;
    public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }

    private bool _stopIfTrue;
    public bool StopIfTrue { get => _stopIfTrue; set => Set(ref _stopIfTrue, value); }

    private Style _declaration = Style.Default;
    public Style Declaration { get => _declaration; set => Set(ref _declaration, value); }

    public Color? ForeColor
    {
        get => Declaration.ForeColor;
        set => Declaration = Declaration with { ForeColor = value };
    }

    public Color? BackgroundColor
    {
        get => Declaration.BackgroundColor;
        set => Declaration = Declaration with { BackgroundColor = value };
    }

    public Color? BackgroundGradientEndColor
    {
        get => Declaration.BackgroundGradientEndColor;
        set => Declaration = Declaration with { BackgroundGradientEndColor = value };
    }

    public int BackgroundGradientAngle
    {
        get => Declaration.BackgroundGradientAngle;
        set => Declaration = Declaration with { BackgroundGradientAngle = value };
    }

    public BackgroundGradientType BackgroundGradient
    {
        get => Declaration.BackgroundGradient;
        set => Declaration = Declaration with { BackgroundGradient = value };
    }

    public bool Bold
    {
        get => Declaration.Font?.Style.HasFlag(FontStyle.Bold) == true;
        set => Declaration = Declaration.WithFontStyle(FontStyle.Bold, value);
    }

    public bool Italic
    {
        get => Declaration.Font?.Style.HasFlag(FontStyle.Italic) == true;
        set => Declaration = Declaration.WithFontStyle(FontStyle.Italic, value);
    }

    internal ConditionalFormatRule Clone() => From(ToConditionalFormat());

    internal ConditionalFormat ToConditionalFormat() => new(Condition, Declaration, Enabled, StopIfTrue);

    internal static ConditionalFormatRule From(ConditionalFormat rule)
        => new() { Condition = rule.Condition, Declaration = rule.Style, Enabled = rule.Enabled, StopIfTrue = rule.StopIfTrue };
}
