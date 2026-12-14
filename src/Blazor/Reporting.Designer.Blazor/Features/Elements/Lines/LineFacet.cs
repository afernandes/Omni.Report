using Reporting.Elements;

namespace Reporting.Designer.Blazor.ViewModels;

/// <summary>Straight rule.</summary>
internal sealed class LineFacet : ElementFacet
{
    internal override IReadOnlyList<DesignerElementKind> Kinds => [DesignerElementKind.Line];
    internal override bool Owns(ReportElement element) => element is LineElement;

    internal override ReportElement Build(ElementViewModel vm) =>
        new LineElement { Bounds = vm.Bounds, Direction = vm.Line.Direction, Pen = vm.Line.Pen };

    internal override void Read(ElementViewModel vm, ReportElement element)
    {
        var line = (LineElement)element;
        vm.Line.Direction = line.Direction;
        vm.Line.Pen = line.Pen;
    }
}
