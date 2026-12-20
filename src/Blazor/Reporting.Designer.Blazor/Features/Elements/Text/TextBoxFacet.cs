using Reporting.Elements;

namespace Reporting.Designer.Blazor.ViewModels;

/// <summary>Expression-bound text, optionally auto-sizing.</summary>
internal sealed class TextBoxFacet : ElementFacet
{
    internal override IReadOnlyList<DesignerElementKind> Kinds => [DesignerElementKind.TextBox];
    internal override bool Owns(ReportElement element) => element is TextBoxElement;

    internal override ReportElement Build(ElementViewModel vm) => new TextBoxElement
    {
        Expression = vm.Content.Expression,
        Bounds = vm.Bounds,
        Angle = vm.Content.Angle,
        CanGrow = vm.Content.CanGrow,
        CanShrink = vm.Content.CanShrink,
        CanBreak = vm.Content.CanBreak,
        Paragraphs = vm.Content.Paragraphs,
        TextRuns = vm.Content.TextRuns,
    };

    internal override void Read(ElementViewModel vm, ReportElement element)
    {
        var tb = (TextBoxElement)element;
        vm.Content.Expression = tb.Expression;
        vm.Content.Angle = tb.Angle;
        vm.Content.CanGrow = tb.CanGrow;
        vm.Content.CanShrink = tb.CanShrink;
        vm.Content.CanBreak = tb.CanBreak;
        vm.Content.Paragraphs = tb.Paragraphs;
        vm.Content.TextRuns = tb.TextRuns;
    }
}
