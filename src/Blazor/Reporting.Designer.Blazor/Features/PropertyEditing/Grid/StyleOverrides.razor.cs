using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Components;

public partial class StyleOverrides
{
    private static readonly (StyleReset Property, string Label)[] Properties =
    [
        (StyleReset.Font, "Font"),
        (StyleReset.ForeColor, "Text color"),
        (StyleReset.BackgroundColor, "Background color"),
        (StyleReset.BackgroundImage, "Background image"),
        (StyleReset.Border, "Border"),
        (StyleReset.Padding, "Padding"),
        (StyleReset.Format, "Format"),
        (StyleReset.HorizontalAlignment, "Horizontal alignment"),
        (StyleReset.VerticalAlignment, "Vertical alignment"),
        (StyleReset.WordWrap, "Word wrap")
    ];

    [Parameter, EditorRequired] public ElementViewModel Element { get; set; } = null!;
    protected override ElementViewModel EditedElement => Element;
    private StyleReset _property = StyleReset.Font;
    private string Path => $"Style.{_property}";
    private bool IsBound => SelectionEdit.IsBound(Element, Path);

    private void Apply(bool inherit) =>
        SelectionEdit.Apply([Element], EditHistory, "Edit properties", item =>
            item.LocalStyle = inherit ? item.LocalStyle.Inherit(_property) : item.LocalStyle.RestoreDefaults(_property), Path);
}
