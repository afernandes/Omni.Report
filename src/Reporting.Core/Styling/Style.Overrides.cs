using System.Text.Json.Serialization;

namespace Reporting.Styling;

public sealed partial record Style
{
    /// <summary>Attributes supplied by a non-null font. An ordinary font specifies every attribute.</summary>
    public FontParts FontParts { get; init; } = FontParts.All;

    /// <summary>Edges supplied by a non-null border. An ordinary border specifies all four edges.</summary>
    public BorderEdges BorderEdges { get; init; } = BorderEdges.All;

    /// <summary>Restore these properties to their defaults when no replacement value is supplied.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public StyleReset Reset { get; init; }

    /// <summary>Remove local values and suppress the corresponding inherited defaults.</summary>
    public Style RestoreDefaults(StyleReset properties) => Clear(properties, inherit: false);

    private Style Clear(StyleReset properties, bool inherit)
    {
        if ((properties & ~StyleReset.All) != 0) throw new ArgumentOutOfRangeException(nameof(properties));
        bool fill = properties.HasFlag(StyleReset.BackgroundColor);
        return this with
        {
            Reset = inherit ? Reset & ~properties : Reset | (properties & ~(StyleReset.HorizontalAlignment | StyleReset.VerticalAlignment | StyleReset.WordWrap)),
            LocalHorizontalAlignment = properties.HasFlag(StyleReset.HorizontalAlignment)
                ? (inherit ? null : Styling.HorizontalAlignment.Left) : LocalHorizontalAlignment,
            LocalVerticalAlignment = properties.HasFlag(StyleReset.VerticalAlignment)
                ? (inherit ? null : Styling.VerticalAlignment.Top) : LocalVerticalAlignment,
            LocalWordWrap = properties.HasFlag(StyleReset.WordWrap) ? (inherit ? null : true) : LocalWordWrap,
            ForeColor = properties.HasFlag(StyleReset.ForeColor) ? null : ForeColor,
            BackgroundColor = fill ? null : BackgroundColor,
            BackgroundGradient = fill ? BackgroundGradientType.None : BackgroundGradient,
            BackgroundGradientEndColor = fill ? null : BackgroundGradientEndColor,
            BackgroundGradientAngle = fill ? 0 : BackgroundGradientAngle,
            BackgroundImage = properties.HasFlag(StyleReset.BackgroundImage) ? null : BackgroundImage,
            Font = properties.HasFlag(StyleReset.Font) ? null : Font,
            FontParts = properties.HasFlag(StyleReset.Font) ? FontParts.All : FontParts,
            Border = properties.HasFlag(StyleReset.Border) ? null : Border,
            BorderEdges = properties.HasFlag(StyleReset.Border) ? BorderEdges.All : BorderEdges,
            Format = properties.HasFlag(StyleReset.Format) ? null : Format,
            Padding = properties.HasFlag(StyleReset.Padding) ? null : Padding
        };
    }

    /// <summary>Remove local values and let the parent supply these properties again.</summary>
    public Style Inherit(StyleReset properties) => Clear(properties, inherit: true);

    /// <summary>Change only the listed font attributes, preserving the other inherited attributes.</summary>
    public Style WithFont(Font value, FontParts parts)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (parts == FontParts.None || (parts & ~FontParts.All) != 0) throw new ArgumentOutOfRangeException(nameof(parts));
        var current = Font ?? Styling.Font.Default;
        var flags = (FontStyle)(parts & (FontParts.Bold | FontParts.Italic | FontParts.Underline | FontParts.Strikeout));
        return this with
        {
            Font = new Font(parts.HasFlag(FontParts.Family) ? value.Family : current.Family,
                parts.HasFlag(FontParts.Size) ? value.Size : current.Size,
                (current.Style & ~flags) | (value.Style & flags)),
            FontParts = (Font is null && !Reset.HasFlag(StyleReset.Font) ? FontParts.None : FontParts) | parts
        };
    }

    /// <summary>Enable or disable individual font flags without declaring a family or size.</summary>
    public Style WithFontStyle(FontStyle flags, bool enabled = true)
    {
        if (flags == FontStyle.Regular || (flags & ~(FontStyle.Bold | FontStyle.Italic | FontStyle.Underline | FontStyle.Strikeout)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(flags));
        }
        return WithFont(Styling.Font.Default.WithStyle(enabled ? flags : FontStyle.Regular), (FontParts)flags);
    }

    /// <summary>Apply the changed branch of a compound property after a grid edit or expression evaluation.</summary>
    public Style WithCompoundMember(string property, string member, object value)
    {
        if (property == nameof(Font) && value is Font font)
        {
            return WithFont(font, member switch
            {
                nameof(Styling.Font.Family) => FontParts.Family,
                nameof(Styling.Font.Size) => FontParts.Size,
                nameof(Styling.Font.Style) => FontParts.Bold | FontParts.Italic | FontParts.Underline | FontParts.Strikeout,
                _ => throw new ArgumentException("Unknown font member.", nameof(member))
            });
        }
        if (property == nameof(Border) && value is Border border)
        {
            return WithBorder(border, Enum.Parse<BorderEdges>(member));
        }
        throw new ArgumentException("Expected a font or border member.", nameof(property));
    }

    /// <summary>Change only the selected edges. BorderSide.None explicitly removes an inherited edge.</summary>
    public Style WithBorder(Border value, BorderEdges edges)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (edges == BorderEdges.None || (edges & ~BorderEdges.All) != 0) throw new ArgumentOutOfRangeException(nameof(edges));
        var current = Border ?? Styling.Border.None;
        return this with
        {
            Border = new Border(edges.HasFlag(BorderEdges.Left) ? value.Left : current.Left,
                edges.HasFlag(BorderEdges.Top) ? value.Top : current.Top,
                edges.HasFlag(BorderEdges.Right) ? value.Right : current.Right,
                edges.HasFlag(BorderEdges.Bottom) ? value.Bottom : current.Bottom),
            BorderEdges = (Border is null && !Reset.HasFlag(StyleReset.Border) ? BorderEdges.None : BorderEdges) | edges
        };
    }
}
