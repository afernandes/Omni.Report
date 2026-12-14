using Reporting.Designer.Blazor.Features.Elements;
using Reporting.Geometry;

namespace Reporting.Designer.Blazor.ViewModels;

public sealed class ResizeElementCommand : IDesignerCommand
{
    private readonly IElementSize _element;
    private readonly Unit _oldW, _oldH, _newW, _newH;

    public ResizeElementCommand(ElementViewModel element, Unit newWidth, Unit newHeight)
    {
        _element = element.Common;
        _oldW = _element.Width;
        _oldH = _element.Height;
        _newW = newWidth;
        _newH = newHeight;
    }

    public string Description => "Resize element";

    public void Execute() { _element.Width = _newW; _element.Height = _newH; }
    public void Undo() { _element.Width = _oldW; _element.Height = _oldH; }
}
