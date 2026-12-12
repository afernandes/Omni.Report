using Microsoft.AspNetCore.Components;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Formatting;

public partial class FontStyleSelector
{
    [Parameter] public FontStyle Value { get; set; }
    [Parameter] public FontStyle Mixed { get; set; }
    [Parameter] public EventCallback<FontStyle> Toggle { get; set; }

    private static readonly (FontStyle Flag, string Label, string Icon)[] Styles =
    [
        (FontStyle.Bold, "Bold", "M4 2.5h5a2.75 2.75 0 0 1 0 5.5H4zm0 5.5h5.5a2.75 2.75 0 0 1 0 5.5H4z"),
        (FontStyle.Italic, "Italic", "M7 2.5h7M2 13.5h7M10.5 2.5l-5 11"),
        (FontStyle.Underline, "Underline", "M4 2v5a4 4 0 0 0 8 0V2M2 14h12"),
        (FontStyle.Strikeout, "Strikethrough", "M12 5C12 1 4 1 4 5c0 4 8 2 8 6s-8 4-8 0M1 8h14")
    ];
}
