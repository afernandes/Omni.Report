using System.Collections.ObjectModel;
using Reporting.Common;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Elements;

/// <summary>Keep the authored declaration separate from the values shown as editor fallbacks.</summary>
internal sealed partial class ElementAppearance : Notifying
{
    private bool _newElement = true;
    private Style _declaration = Style.Default;
    private Style Declaration { get => _declaration; set => Set(ref _declaration, value); }

    internal bool HasBackgroundImage => Declaration.BackgroundImage is not null;
    internal bool IsForeColorInherited => Declaration.ForeColor is null;

    public Color ForeColor
    {
        get => Declaration.ForeColor ?? Color.Black;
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

    public string? BasedOn
    {
        get => Declaration.BasedOn;
        set => Declaration = Declaration with { BasedOn = value };
    }

    public Thickness? Padding
    {
        get => Declaration.Padding;
        set => Declaration = Declaration with { Padding = value };
    }

    public Border? Border
    {
        get => Declaration.Border;
        set
        {
            if (value is null)
            {
                Declaration = Declaration with { Border = null, BorderEdges = BorderEdges.All };
                return;
            }
            var current = Border ?? Styling.Border.None;
            var edges = BorderEdges.None;
            if (value.Left != current.Left) edges |= BorderEdges.Left;
            if (value.Top != current.Top) edges |= BorderEdges.Top;
            if (value.Right != current.Right) edges |= BorderEdges.Right;
            if (value.Bottom != current.Bottom) edges |= BorderEdges.Bottom;
            if (edges != BorderEdges.None) Declaration = Declaration.WithBorder(value, edges);
            else if (Border is null) Declaration = Declaration with { Border = value };
        }
    }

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
        if (!_newElement || BasedOn is not null) return Declaration;
        return Declaration with { Font = Declaration.Font ?? Font.Default, ForeColor = ForeColor };
    }

    public void LoadFrom(Style style)
    {
        _newElement = false;
        Declaration = style;
    }

    public void CopyTo(ElementAppearance target)
    {
        target.LoadFrom(Declaration);
        target._newElement = _newElement;
        foreach (var rule in ConditionalFormats) target.ConditionalFormats.Add(rule.Clone());
    }
}
