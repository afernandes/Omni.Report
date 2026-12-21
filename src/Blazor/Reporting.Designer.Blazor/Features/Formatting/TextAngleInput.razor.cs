using System.Globalization;
using Microsoft.AspNetCore.Components;
using Reporting.Geometry;

namespace Reporting.Designer.Blazor.Features.Formatting;

public partial class TextAngleInput
{
    [Parameter] public double? Value { get; set; }
    [Parameter] public bool Disabled { get; set; }
    [Parameter, EditorRequired] public string Label { get; set; } = string.Empty;
    [Parameter] public EventCallback<double> ValueChanged { get; set; }

    private string? Formatted => Value?.ToString(CultureInfo.InvariantCulture);
    private bool _invalid;
    private int _revision;

    private async Task Commit(ChangeEventArgs args)
    {
        if (Disabled) return;
        _invalid = !double.TryParse(args.Value?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var angle)
            || !TextRotation.IsSupported(angle);
        if (_invalid)
        {
            _revision++;
            return;
        }
        await ValueChanged.InvokeAsync(angle);
    }
}
