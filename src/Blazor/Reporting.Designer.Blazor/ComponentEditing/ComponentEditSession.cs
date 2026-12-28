using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.ComponentEditing;

/// <summary>Owns an isolated draft. Only the final snapshot reaches the document history.</summary>
public sealed class ComponentEditSession(DocumentTab document, ElementViewModel target, Type editor, string? notice)
{
    private readonly ReportElement _original = target.ToElement();
    public ElementViewModel Draft { get; } = ElementViewModel.FromElement(target.ToElement());
    public Type Editor { get; } = editor;
    public string? Notice { get; } = notice;
    public CommandHistory LocalHistory { get; } = new();

    public string? Commit(DocumentTab active)
    {
        if (document != active || target.IsLocked || !document.Report.AllElements().Contains(target)
            || !Equals(target.ToElement(), _original))
        {
            return "The component changed. Close the editor and reopen it.";
        }

        var updated = Draft.ToElement() with { Id = _original.Id, Bounds = _original.Bounds };
        if (updated is BarcodeElement { Gs1: { } gs1 } carrier && !Layout.BarcodeInspector.SupportsGs1(carrier.Symbology, gs1))
        {
            return "Unsupported carrier and application profile.";
        }
        if (updated is BarcodeElement code && code.Gs1 is not { Fields.Count: > 0 } && string.IsNullOrWhiteSpace(code.Expression)
            && !code.PropertyExpressions.ContainsKey(nameof(BarcodeElement.Expression)))
        {
            return "Enter a barcode value or expression.";
        }
        if (updated is BarcodeElement barcode && Pdf417EditorValidation.Check(barcode) is { } error)
        {
            return error;
        }
        if (updated is ChartElement chart && chart.Series.Any(s =>
            string.IsNullOrWhiteSpace(s.ValueExpression) || string.IsNullOrWhiteSpace(s.CategoryExpression)))
        {
            return "Enter a category and a value expression for each series.";
        }
        if (updated is SubreportElement { InlineDefinition: not null, ReportId.Length: > 0 })
        {
            return "An embedded report cannot also have a report ID.";
        }
        if (!Equals(_original, updated))
            document.History.Push(new ElementSnapshotCommand(target, _original, updated));
        return null;
    }
}
