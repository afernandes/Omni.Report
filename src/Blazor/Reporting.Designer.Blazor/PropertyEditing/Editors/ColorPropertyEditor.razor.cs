namespace Reporting.Designer.Blazor.PropertyEditing.Editors;

public partial class ColorPropertyEditor
{
    private string Target => Context.Property.Path switch
    {
        "Style.ForeColor" => "text",
        "Style.BackgroundColor" => "background",
        "Style.BackgroundGradientEndColor" => "end",
        "FillColor" => "fill",
        _ => ""
    };
}
