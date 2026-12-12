using Microsoft.AspNetCore.Components;

namespace Reporting.Designer.Blazor.PropertyEditing;

public partial class PropertyFavorite
{
    [CascadingParameter] private PropertyViewOptions? View { get; set; }
    [Parameter, EditorRequired] public string Path { get; set; } = "";
    [Parameter, EditorRequired] public string Label { get; set; } = "";
    private bool Favorite => View?.Favorites.Contains(Path) == true;
}
