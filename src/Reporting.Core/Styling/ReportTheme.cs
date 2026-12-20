using Reporting.Common;

namespace Reporting.Styling;

/// <summary>A portable, immutable set of named style defaults. Tenant identity belongs to the host.</summary>
public sealed class ReportTheme
{
    /// <summary>Stable theme identifier within the company catalog.</summary>
    public string Id { get; }

    /// <summary>Exact version supplied by the host.</summary>
    public string Version { get; }

    /// <summary>Declarative defaults keyed by ordinal style name.</summary>
    public EquatableDictionary<string, Style> Styles { get; }

    /// <summary>Creates a self-contained theme without executable expressions or external images.</summary>
    public ReportTheme(string id, string version, IReadOnlyDictionary<string, Style> styles)
    {
        ArgumentNullException.ThrowIfNull(styles);
        ValidateName(id);
        ValidateName(version);
        if (styles.Count is < 1 or > 512)
        {
            throw new ArgumentException("A theme must contain between 1 and 512 styles.", nameof(styles));
        }

        Id = id;
        Version = version;
        Styles = new(styles);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (name, style) in Styles)
        {
            ValidateName(name);
            ArgumentNullException.ThrowIfNull(style);
            if (style.BackgroundImage is not null || style.Font is { Size: <= 0 or > 1000 }
                || (style.Font is { } font && (!double.IsFinite(font.Size) || string.IsNullOrWhiteSpace(font.Family)
                    || (font.Style & ~(FontStyle.Bold | FontStyle.Italic | FontStyle.Underline | FontStyle.Strikeout)) != 0))
                || (style.Border is { } border && new[] { border.Left, border.Top, border.Right, border.Bottom }
                    .Any(side => side is null || !Enum.IsDefined(side.Style) || side.Thickness.Mils < 0))
                || !Enum.IsDefined(style.BackgroundGradient)
                || !Enum.IsDefined(style.HorizontalAlignment) || !Enum.IsDefined(style.VerticalAlignment)
                || (style.FontParts & ~FontParts.All) != 0 || (style.BorderEdges & ~BorderEdges.All) != 0
                || (style.Reset & ~StyleReset.All) != 0
                || (style.Font is not null && style.FontParts == FontParts.None)
                || (style.Border is not null && style.BorderEdges == BorderEdges.None))
            {
                throw new ArgumentException("Unsupported theme style.", nameof(styles));
            }
            visited.Clear();
            for (string? key = name; key is not null;)
            {
                if (!visited.Add(key) || !Styles.TryGetValue(key, out var parent) || parent is null)
                {
                    throw new ArgumentException("Missing or cyclic theme style reference.", nameof(styles));
                }
                key = parent.BasedOn;
            }
        }
    }

    private static void ValidateName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Length > 128 || name.Trim() != name || name.Any(char.IsControl))
        {
            throw new ArgumentException("Invalid theme identifier.", nameof(name));
        }
    }
}
