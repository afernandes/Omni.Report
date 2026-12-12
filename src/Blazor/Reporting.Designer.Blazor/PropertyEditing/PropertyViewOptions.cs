using Microsoft.AspNetCore.Components;

namespace Reporting.Designer.Blazor.PropertyEditing;

internal sealed record PropertyViewOptions(
    string Filter, bool Alphabetical, IReadOnlySet<string> Favorites, EventCallback<string> ToggleFavorite)
{
    public bool Matches(string path, bool changed, bool bound) => Filter switch
    {
        "favorites" => Favorites.Contains(path),
        "changed" => changed,
        "bound" => bound,
        _ => false
    };
}
