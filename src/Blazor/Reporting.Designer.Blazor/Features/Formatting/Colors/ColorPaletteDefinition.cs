using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Formatting.Colors;

/// <summary>A named set of literal colors offered by the host.</summary>
public sealed class ColorPaletteDefinition(string name)
{
    private readonly Dictionary<string, Color> _colors = new(StringComparer.OrdinalIgnoreCase);

    public string Name { get; } = name;
    public IReadOnlyDictionary<string, Color> Colors => _colors;

    public ColorPaletteDefinition Add(string label, string hex)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        _colors.Add(label.Trim(), Color.FromHex(hex));
        return this;
    }
}
