using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Reporting.Designer.Blazor.Features.Formatting;

public partial class FontPicker
{
    [Inject] private IJSRuntime Js { get; set; } = default!;
    [CascadingParameter] private DesignerResources? Resources { get; set; }
    [Parameter] public string? Family { get; set; }
    [Parameter] public double? Size { get; set; }
    [Parameter] public EventCallback<string> FamilyChanged { get; set; }
    [Parameter] public EventCallback<double> SizeChanged { get; set; }

    private ElementReference _host;
    private int _revision;
    private bool SizeMode => SizeChanged.HasDelegate;
    private string Label => SizeMode ? T("Suggested sizes") : T("Font family");
    private string? FormattedSize => Size?.ToString("G", CultureInfo.CurrentCulture);

    internal static bool TrySize(string? input, out double value) =>
        double.TryParse(input?.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out value) && value is >= 1 and <= 999;

    private async Task CommitSize(ChangeEventArgs args)
    {
        if (TrySize(args.Value?.ToString(), out var value) && Size != value)
            await SizeChanged.InvokeAsync(value);
        _revision++;
    }

    private async Task CommitChoiceAsync(ChangeEventArgs args)
    {
        if (SizeMode)
        {
            await CommitSize(args);
            return;
        }
        if (args.Value?.ToString()?.Trim() is not { Length: > 0 } family) return;
        await FamilyChanged.InvokeAsync(family);
        if (Resources is not null) await Resources.RememberFontAsync(family);
    }

    private async Task OpenAsync()
    {
        var options = Resources?.FontOptions ?? new DesignerFontOptions();
        var groups = new Dictionary<string, string[]>();
        if (SizeMode)
        {
            groups[Label] = options.Sizes.Where(s => s is >= 1 and <= 999).Distinct().Order()
                .Select(s => s.ToString(CultureInfo.CurrentCulture)).ToArray();
        }
        else
        {
            groups[T("Recent fonts")] = Resources?.RecentFonts ?? [];
            groups[T("In this report")] = Resources?.ReportFonts ?? [];
            groups[T("All fonts")] = Resources?.Fonts.ToArray() ?? options.Families;
        }
        var resolver = Reporting.Fonts.ReportFonts.Current ?? new Reporting.Rendering.Skia.ReportFontBuilder().Build();
        var warnings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!SizeMode)
        {
            var privateOnly = resolver.Faces.Where(f => !f.AllowWebEmbedding)
                .Select(f => f.Family).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var family in groups[T("All fonts")])
            {
                if (!resolver.IsAvailable(family))
                    warnings[family] = T("Font family unavailable.") + " → " + resolver.Resolve(new Styling.Font(family, 10)).Family;
                else if (privateOnly.Contains(family))
                    warnings[family] = T("Server font. Web embedding is disabled.");
            }
        }
        await Js.InvokeVoidAsync("omniDesigner.openFontPicker", _host, new
        {
            groups, warnings, size = SizeMode, value = SizeMode ? FormattedSize : Family,
            search = T("Search fonts…"), empty = T("No matching fonts"), use = T("Use font"),
            sample = T("Sample text · 1,234.56"), label = Label
        });
    }
}
