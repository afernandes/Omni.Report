using Microsoft.AspNetCore.Components;
using Reporting.Paper;

namespace Reporting.Designer.Blazor.Components;

public partial class PageFormGuide
{
    [Parameter, EditorRequired] public PageSetup Setup { get; set; } = null!;
    [Parameter] public double? PixelsPerMm { get; set; }
    [Parameter] public bool ShowGuideOpacity { get; set; }
    private PageForm? _previous;
    private string? _source;
    private string? _style;

    protected override void OnParametersSet()
    {
        if (Setup.Form is not { } form) return;
        var box = form.GetBounds(Setup);
        if (_previous is null || _previous.Data != form.Data)
        {
            var mime = form.Data[0] == 137 ? "png" : "jpeg";
            _source = $"data:image/{mime};base64,{Convert.ToBase64String(form.Data.ToArray())}";
            _previous = form;
        }
        var width = Setup.PageWidth.Mils;
        var height = Setup.PageHeight.Mils;
        var fit = form.PreserveAspectRatio ? "contain" : "fill";
        if (PixelsPerMm is { } scale)
        {
            _style = FormattableString.Invariant($"position:absolute;pointer-events:none;user-select:none;left:{box.X.ToMm() * scale}px;top:{box.Y.ToMm() * scale}px;width:{box.Width.ToMm() * scale}px;height:{box.Height.ToMm() * scale}px;object-fit:{fit};opacity:{form.GuideOpacity};max-width:none;");
            return;
        }
        _style = FormattableString.Invariant($"position:absolute;pointer-events:none;user-select:none;left:{100d * box.X.Mils / width}%;top:{100d * box.Y.Mils / height}%;width:{100d * box.Width.Mils / width}%;height:{100d * box.Height.Mils / height}%;object-fit:{fit};opacity:{(ShowGuideOpacity ? form.GuideOpacity : 1)};max-width:none;");
    }
}
