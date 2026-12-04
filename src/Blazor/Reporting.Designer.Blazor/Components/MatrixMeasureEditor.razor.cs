using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Components;

public partial class MatrixMeasureEditor
{
    [Parameter, EditorRequired] public ElementViewModel Element { get; set; } = default!;
    protected override ElementViewModel EditedElement => Element;
    private static string Value(ChangeEventArgs args) => args.Value?.ToString() ?? string.Empty;
}
