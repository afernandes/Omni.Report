namespace Reporting.Designer.Blazor.Features.Formatting;

/// <summary>Suggestions for authoring. Rendering uses the report font resolver.</summary>
public sealed class DesignerFontOptions
{
    public bool IncludeSystemFonts { get; set; }
    public Styling.Font? DefaultFont { get; set; }

    public DesignerFontOptions SetDefault(string family, double size)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(family);
        if (!(size is >= 1 and <= 999)) throw new ArgumentOutOfRangeException(nameof(size));
        DefaultFont = new Styling.Font(family.Trim(), size);
        return this;
    }

    public DesignerFontOptions SetSuggestedSizes(params double[] sizes)
    {
        ArgumentNullException.ThrowIfNull(sizes);
        if (sizes.Any(s => !(s is >= 1 and <= 999))) throw new ArgumentOutOfRangeException(nameof(sizes));
        Sizes = sizes.Distinct().Order().ToArray();
        return this;
    }

    public int RecentLimit { get; set; } = 5;
    public string[] Families { get; set; } =
        ["Arial", "Calibri", "Courier New", "Georgia", "Inter", "Segoe UI", "Times New Roman", "Verdana"];
    public double[] Sizes { get; set; } =
        [6, 7, 8, 9, 10, 11, 12, 14, 16, 18, 20, 22, 24, 26, 28, 36, 48, 72];
}
