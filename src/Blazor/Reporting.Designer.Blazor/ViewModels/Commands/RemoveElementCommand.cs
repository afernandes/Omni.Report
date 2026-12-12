using Reporting.Geometry;
namespace Reporting.Designer.Blazor.ViewModels;

public sealed class RemoveElementCommand : IDesignerCommand
{
    private readonly BandViewModel _band;
    private readonly ElementViewModel _element;
    private readonly ElementViewModel? _parent;
    private int _index;

    public RemoveElementCommand(BandViewModel band, ElementViewModel element)
    {
        _band = band;
        _element = element;
        _parent = element.ParentElement;
    }

    public string Description => $"Remove {_element.Kind}";

    public void Execute()
    {
        _index = (_parent?.Children ?? _band.Elements).IndexOf(_element);
        if (_index < 0) throw new InvalidOperationException("The element is no longer in its container.");
        if (_parent is null)
            _band.RemoveElement(_element);
        else
            _parent.RemoveChild(_element);
    }

    public void Undo()
    {
        if (_parent is not null)
        {
            _parent.AttachChild(_element, _index);
            return;
        }

        _band.AddElement(_element);
        _band.Elements.Move(_band.Elements.Count - 1, Math.Clamp(_index, 0, _band.Elements.Count - 1));
    }
}
