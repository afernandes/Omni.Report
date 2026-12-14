namespace Reporting.Designer.Blazor.ViewModels;

/// <summary>The reference label for a parameter type, independent of its serialized identifier.</summary>
internal static class DesignerFieldTypeLabel
{
    internal static string Of(DesignerFieldType type) => type switch
    {
        DesignerFieldType.Text => "Text",
        DesignerFieldType.Number => "Number",
        DesignerFieldType.Date => "Date",
        DesignerFieldType.Bool => "Yes/No",
        DesignerFieldType.Money => "Currency",
        _ => type.ToString(),
    };
}
