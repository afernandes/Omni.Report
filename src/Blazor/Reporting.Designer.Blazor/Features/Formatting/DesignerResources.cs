using Reporting.Designer.Blazor.Features.Workspace;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Formatting;

internal sealed class DesignerResources(IEnumerable<IReportResourceProvider> providers, Func<WorkspacePreferences> preferences,
    Func<WorkspacePreferences, Task> save)
{
    public HashSet<string> Favorites { get; } = new(StringComparer.Ordinal);
    public IEnumerable<string> Fonts => providers.SelectMany(p => p.Fonts)
        .Concat(["Arial", "Calibri", "Courier New", "Georgia", "Inter", "Segoe UI", "Times New Roman", "Verdana"]).Distinct();
    public IEnumerable<Color> Colors => preferences().RecentColors.Concat(providers.SelectMany(p => p.Colors)).Distinct();

    public Task RememberAsync(Color color) => save(preferences() with
    {
        RecentColors = preferences().RecentColors.Prepend(color).Distinct().Take(8).ToArray()
    });

    public Task SaveFavoritesAsync() => save(preferences() with { FavoritePaths = Favorites.ToArray() });
}
