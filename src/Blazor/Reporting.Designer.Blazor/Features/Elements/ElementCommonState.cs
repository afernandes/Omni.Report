using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;

namespace Reporting.Designer.Blazor.Features.Elements;

/// <summary>Shared layout and editor state. Selection belongs to the current interaction only.</summary>
internal sealed class ElementCommonState : Notifying, IElementPosition, IElementSize
{
    private string? _name;
    public string? Name { get => _name; set => Set(ref _name, value); }

    private Unit _x = Unit.Zero;
    public Unit X { get => _x; set => Set(ref _x, value); }

    private Unit _y = Unit.Zero;
    public Unit Y { get => _y; set => Set(ref _y, value); }

    private Unit _width = Unit.FromMm(40);
    public Unit Width { get => _width; set => Set(ref _width, value); }

    private Unit _height = Unit.FromMm(6);
    public Unit Height { get => _height; set => Set(ref _height, value); }

    private bool _isSelected;
    public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }

    private bool _isVisible = true;
    public bool IsVisible { get => _isVisible; set => Set(ref _isVisible, value); }

    private bool _isLocked;
    public bool IsLocked { get => _isLocked; set => Set(ref _isLocked, value); }

    public Rectangle Bounds
    {
        get => new(X, Y, Width, Height);
        set
        {
            X = value.X;
            Y = value.Y;
            Width = value.Width;
            Height = value.Height;
        }
    }

    public void CopyTo(ElementCommonState target)
    {
        target.Name = Name;
        target.Bounds = Bounds;
        target.IsVisible = IsVisible;
        target.IsLocked = IsLocked;
    }
}
