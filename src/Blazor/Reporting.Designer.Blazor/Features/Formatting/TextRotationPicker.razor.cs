using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.Features.Formatting;

public partial class TextRotationPicker
{
    [Parameter, EditorRequired] public DesignerState State { get; set; } = default!;
    [Parameter, EditorRequired] public IReadOnlyList<ElementViewModel> Items { get; set; } = [];

    private static readonly int[] Angles = [0, 90, 180, 270];
    private static readonly string[] Directions = ["→", "↓", "←", "↑"];
    private const string Path = nameof(TextElement.Angle);
    private readonly string _hintId = $"rotation-{Guid.NewGuid():N}";
    private readonly Dictionary<int, string?> _errors = [];
    private string? _hint;
    private string _value = "";
    private bool _bound;
    private bool _canRotate;

    protected override void OnParametersSet() => Refresh();

    private void Refresh()
    {
        var controls = Items.Select(item => (TextElement)item.ToElement()).ToArray();
        _bound = Items.Any(item => SelectionEdit.IsBound(item, Path));
        _value = !_bound && controls.Length > 0 && controls.All(c => c.Angle == controls[0].Angle)
            ? controls[0].Angle.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
        foreach (int angle in Angles)
        {
            _errors[angle] = controls.Select(c => Error(c, angle)).FirstOrDefault(error => error != null);
        }
        _canRotate = !_bound && controls.All(c => Error(c, Next(c.Angle)) == null);
        _hint = _bound ? "Edit the expression first" : _errors[180] ?? _errors[90];
    }

    private static double Next(double angle) => (angle + 90) % 360;

    private static string? Error(TextElement control, double angle) =>
        (control with { Angle = angle }).GetRotationError(beforeEvaluation: true);

    private void Choose(ChangeEventArgs args)
    {
        if (int.TryParse(args.Value?.ToString(), out int angle) && Angles.Contains(angle))
        {
            Apply(angle);
        }
    }

    private void Apply(int? angle = null)
    {
        if (Items.Any(item => item.ToElement() is not TextElement control ||
            Error(control, angle ?? Next(control.Angle)) != null))
        {
            return;
        }

        SelectionEdit.Apply(Items, State.History, "Rotate text",
            item => item.Content.Angle = angle ?? Next(item.Content.Angle), Path);
        Refresh();
    }
}
