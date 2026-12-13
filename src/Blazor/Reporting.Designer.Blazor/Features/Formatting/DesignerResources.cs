using Reporting.Designer.Blazor.Features.Formatting.Colors;
using Reporting.Designer.Blazor.Features.Workspace;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Formatting;

internal sealed class DesignerResources(IEnumerable<IReportResourceProvider> providers, Func<WorkspacePreferences> preferences,
    Func<WorkspacePreferences, Task> save)
{
    public HashSet<string> Favorites { get; } = new(StringComparer.Ordinal);
    public DesignerFontOptions FontOptions { get; init; } = new();
    public Func<IEnumerable<string>> UsedFonts { get; init; } = () => [];
    public string[] ReportFonts => Sorted(UsedFonts());
    public string[] RecentFonts => preferences().RecentFonts.Take(Math.Max(0, FontOptions.RecentLimit)).ToArray();
    public IEnumerable<string> Fonts => Sorted(providers.SelectMany(p => p.Fonts)
        .Concat(Reporting.Fonts.ReportFonts.Current?.Faces.Select(f => f.Family) ?? [])
        .Concat(FontOptions.IncludeSystemFonts ? SkiaSharp.SKFontManager.Default.FontFamilies : [])
        .Append(FontOptions.DefaultFont?.Family ?? string.Empty)
        .Concat(FontOptions.Families).Concat(ReportFonts).Concat(RecentFonts));

    private static string[] Sorted(IEnumerable<string> values) => values
        .Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim())
        .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();

    public Task RememberFontAsync(string family) => save(preferences() with
    {
        RecentFonts = RecentFonts.Prepend(family).Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(Math.Clamp(FontOptions.RecentLimit, 0, 50)).ToArray()
    });

    public ReportPalette? Palette { get; init; }
    public DesignerColorOptions ColorOptions { get; init; } = new();
    public Func<Style?> SelectionColors { get; init; } = () => null;
    public Func<IEnumerable<Color>> UsedColors { get; init; } = () => [];
    public IEnumerable<Color> HostColors => providers.SelectMany(p => p.Colors).Distinct();
    public IEnumerable<Color> RecentColors => preferences().RecentColors.Take(RecentLimit);
    private int RecentLimit => Math.Clamp(ColorOptions.RecentLimit, 0, 64);
    internal Dictionary<string, Color> LastColors { get; } = new();

    public Task RememberAsync(Color color) => save(preferences() with
    {
        RecentColors = preferences().RecentColors.Prepend(color).Distinct().Take(RecentLimit).ToArray()
    });

    public Task SaveFavoritesAsync() => save(preferences() with { FavoritePaths = Favorites.ToArray() });
}
