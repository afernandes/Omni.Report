namespace Reporting.Designer.Blazor.Features.Formatting.Colors;

/// <summary>Configures workspace colors and additional named palettes.</summary>
public sealed class DesignerColorOptions
{
    private readonly List<ColorPaletteDefinition> _palettes = [];

    public int RecentLimit { get; set; } = 8;
    public IReadOnlyList<ColorPaletteDefinition> Palettes => _palettes;

    public DesignerColorOptions AddPalette(string name, Action<ColorPaletteDefinition> configure)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(configure);
        var palette = new ColorPaletteDefinition(name.Trim());
        configure(palette);
        _palettes.Add(palette);
        return this;
    }
}
