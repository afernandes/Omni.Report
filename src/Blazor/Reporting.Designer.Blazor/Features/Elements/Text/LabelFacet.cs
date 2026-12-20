using Reporting.Elements;

namespace Reporting.Designer.Blazor.ViewModels;

/// <summary>Static caption.</summary>
internal sealed class LabelFacet : ElementFacet
{
    internal override IReadOnlyList<DesignerElementKind> Kinds => [DesignerElementKind.Label];
    internal override bool Owns(ReportElement element) => element is LabelElement;

    internal override ReportElement Build(ElementViewModel vm) =>
        new LabelElement { Text = vm.Content.Text, Angle = vm.Content.Angle, Bounds = vm.Bounds };

    internal override void Read(ElementViewModel vm, ReportElement element)
    {
        var label = (LabelElement)element;
        vm.Content.Text = label.Text;
        vm.Content.Angle = label.Angle;
    }
}
