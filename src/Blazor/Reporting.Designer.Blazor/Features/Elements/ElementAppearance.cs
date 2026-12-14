using Reporting.Designer.Blazor.Features.Elements.Text;
using System.Collections.ObjectModel;
using Reporting.Common;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Elements;

/// <summary>Shared style values and the distinction between inherited values and editor defaults.</summary>
internal sealed class ElementAppearance : Notifying
{
    // Style.BackgroundImage: complex record with no dedicated editor yet — preserved verbatim across edit→save
    // so editing an unrelated property (via ToElement) never silently drops an element's background image.
    private Reporting.Styling.BackgroundImage? _backgroundImage;

    internal ElementTypography Typography { get; } = new();

    public ElementAppearance() => Typography.Changed += RaiseChanged;

    private bool _foreColorInherited;
    internal bool HasBackgroundImage => _backgroundImage is not null;
    private Color _foreColor = Color.Black;
    internal bool IsForeColorInherited => _foreColorInherited;
    public Color ForeColor
    {
        get => _foreColor;
        set
        {
            _foreColorInherited = false;
            Set(ref _foreColor, value);
        }
    }

    private Color? _backgroundColor;
    public Color? BackgroundColor { get => _backgroundColor; set => Set(ref _backgroundColor, value); }

    private Color? _backgroundGradientEndColor;
    public Color? BackgroundGradientEndColor { get => _backgroundGradientEndColor; set => Set(ref _backgroundGradientEndColor, value); }

    private int _backgroundGradientAngle;
    public int BackgroundGradientAngle { get => _backgroundGradientAngle; set => Set(ref _backgroundGradientAngle, value); }

    private BackgroundGradientType _backgroundGradient = BackgroundGradientType.None;
    public BackgroundGradientType BackgroundGradient { get => _backgroundGradient; set => Set(ref _backgroundGradient, value); }

    private string? _basedOn;
    public string? BasedOn { get => _basedOn; set => Set(ref _basedOn, value); }

    private Thickness? _padding;
    public Thickness? Padding { get => _padding; set => Set(ref _padding, value); }

    private Border? _border;
    public Border? Border { get => _border; set => Set(ref _border, value); }

    public ObservableCollection<ConditionalFormatRule> ConditionalFormats { get; } = new();

    public EquatableArray<ConditionalFormat> BuildFormats() => ConditionalFormats.Count == 0
        ? EquatableArray<ConditionalFormat>.Empty
        : new(ConditionalFormats.Select(rule => rule.ToConditionalFormat()));

    public void LoadFormats(IEnumerable<ConditionalFormat> rules)
    {
        foreach (var rule in rules) ConditionalFormats.Add(ConditionalFormatRule.From(rule));
    }

    public Style ToStyle()
    {
        return new Style(
            Font: Typography.BuildFont(),
            ForeColor: _foreColorInherited ? null : ForeColor,
            BackgroundColor: BackgroundColor,
            Border: Border,
            Padding: Padding,
            HorizontalAlignment: Typography.HorizontalAlignment,
            VerticalAlignment: Typography.VerticalAlignment,
            WordWrap: Typography.WordWrap,
            Format: Typography.Format,
            BackgroundImage: _backgroundImage,
            BackgroundGradientEndColor: BackgroundGradientEndColor,
            BackgroundGradientAngle: BackgroundGradientAngle,
            BackgroundGradient: BackgroundGradient,
            BasedOn: BasedOn);
    }

    public void LoadFrom(Style style)
    {
        Typography.LoadFrom(style);
        ForeColor = style.ForeColor ?? Color.Black;
        BackgroundColor = style.BackgroundColor;
        BackgroundGradientEndColor = style.BackgroundGradientEndColor;
        BackgroundGradientAngle = style.BackgroundGradientAngle;
        BackgroundGradient = style.BackgroundGradient;
        BasedOn = style.BasedOn;
        _backgroundImage = style.BackgroundImage; // preserved (no editor yet) so edits don't drop it
        Padding = style.Padding;
        Border = style.Border;
        // Restore inheritance after assigning the editor fallback.
        _foreColorInherited = style.ForeColor is null;
    }

    public void CopyTo(ElementAppearance target)
    {
        target.LoadFrom(ToStyle());
        foreach (var rule in ConditionalFormats) target.ConditionalFormats.Add(rule.Clone());
    }
}
