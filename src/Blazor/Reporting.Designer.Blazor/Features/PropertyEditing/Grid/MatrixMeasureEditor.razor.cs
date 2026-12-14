using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Components;

public partial class MatrixMeasureEditor
{
    [Parameter] public string? FieldListId { get; set; }
    [Parameter, EditorRequired] public ElementViewModel Element { get; set; } = default!;
    /// <summary>Opens the expression editor for the selected matrix measure.</summary>
    [Parameter] public EventCallback<int> OnEditMeasure { get; set; }
    protected override ElementViewModel EditedElement => Element;
    private static string Value(ChangeEventArgs args) => args.Value?.ToString() ?? string.Empty;
}
