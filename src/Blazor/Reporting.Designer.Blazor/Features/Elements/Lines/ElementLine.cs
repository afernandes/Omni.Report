using Reporting.Elements;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.ViewModels;

/// <summary>Line-specific state. Position and size remain owned by the common element state.</summary>
internal sealed class ElementLine : Notifying
{
    private static readonly BorderSide DefaultPen = new LineElement().Pen;
    private LineDirection _direction = LineElement.DefaultDirection;
    private BorderSide _pen = DefaultPen;

    internal ElementLine(Action changed) => Changed += changed;

    internal LineDirection Direction
    {
        get => _direction;
        set => Set(ref _direction, value);
    }

    internal BorderSide Pen
    {
        get => _pen;
        set => Set(ref _pen, value);
    }

    internal void CopyTo(ElementLine target)
    {
        target.Direction = Direction;
        target.Pen = Pen;
    }
}
