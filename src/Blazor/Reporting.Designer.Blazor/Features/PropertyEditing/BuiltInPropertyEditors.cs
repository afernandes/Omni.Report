using Reporting.Designer.Blazor.PropertyEditing.Editors;

namespace Reporting.Designer.Blazor.PropertyEditing;

internal static class BuiltInPropertyEditors
{
    private static readonly Dictionary<string, Type> Editors = new(StringComparer.Ordinal)
    {
        ["compound"] = typeof(CompoundSummaryPropertyEditor),
        ["enum"] = typeof(EnumPropertyEditor),
        ["color-picker"] = typeof(ColorPropertyEditor),
        ["unit-spinner"] = typeof(UnitPropertyEditor),
        ["text-angle"] = typeof(TextAnglePropertyEditor),
        ["number"] = typeof(NumberPropertyEditor),
        ["toggle"] = typeof(BooleanPropertyEditor),
        ["font"] = typeof(FontPropertyEditor),
        ["h-align"] = typeof(HorizontalAlignmentPropertyEditor),
        ["v-align"] = typeof(VerticalAlignmentPropertyEditor),
        ["border"] = typeof(BorderPropertyEditor),
        ["padding"] = typeof(PaddingPropertyEditor),
        ["format-preset"] = typeof(FormatPropertyEditor),
        ["textarea"] = typeof(MultilinePropertyEditor),
        ["color-hex"] = typeof(HexColorPropertyEditor),
        ["list"] = typeof(ListPropertyEditor),
        ["dict"] = typeof(DictionaryPropertyEditor),
        ["text"] = typeof(TextPropertyEditor),
        ["temporal"] = typeof(TemporalPropertyEditor),
    };

    internal static Type? Find(string id) => Editors.GetValueOrDefault(id);
}
