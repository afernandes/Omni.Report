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
    private const string Path = nameof(IRotationTarget.Angle);
    private readonly string _hintId = $"rotation-{Guid.NewGuid():N}";
    private readonly Dictionary<int, string?> _errors = [];
    private string? _hint;
    private double? _angle;
    private string _value = "";
    private bool _bound;
    private bool _canRotate;
    private bool _freeRotation;

    protected override void OnParametersSet() => Refresh();

    private void Refresh()
    {
        var controls = Items.Select(item => (IRotationTarget)item.ToElement()).ToArray();
        _freeRotation = controls.All(control => control.SupportsFreeRotation);
        _bound = Items.Any(item => SelectionEdit.IsBound(item, Path));
        _angle = !_bound && controls.Length > 0 && controls.All(c => c.Angle == controls[0].Angle)
            ? controls[0].Angle : null;
        _value = _angle?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "";
        foreach (int angle in Angles)
        {
            _errors[angle] = controls.Select(c => Error(c, angle)).FirstOrDefault(error => error != null);
        }
        _canRotate = !_bound && controls.All(c => Error(c, Next(c.Angle)) == null);
        _hint = _bound ? "Edit the expression first" : _errors[180] ?? _errors[90];
        if (_hint == null && controls.Any(c => c.Angle % 90 != 0))
        {
            _hint = "Rotated text may be clipped. Check the preview.";
        }
    }

    private static double Next(double angle) => (angle + 90) % 360;

    private static string? Error(IRotationTarget control, double angle) =>
        RotationSelection.Error(control, angle);

    private void Choose(ChangeEventArgs args)
    {
        if (int.TryParse(args.Value?.ToString(), out int angle) && Angles.Contains(angle))
        {
            Apply(angle);
        }
    }

    private void Apply(double? angle = null)
    {
        if (Items.Any(item => item.ToElement() is not IRotationTarget control ||
            Error(control, angle ?? Next(control.Angle)) != null))
        {
            return;
        }

        SelectionEdit.Apply(Items, State.History, "Rotate content",
            item => RotationSelection.Set(item, angle), Path);
        Refresh();
    }
}
