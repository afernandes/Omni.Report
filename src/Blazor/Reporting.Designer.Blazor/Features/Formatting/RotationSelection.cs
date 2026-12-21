using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;

namespace Reporting.Designer.Blazor.Features.Formatting;

internal static class RotationSelection
{
    public static bool Supports(ElementViewModel item) =>
        item.CellOwner is null && item.ToElement() is IRotationTarget;

    public static string? Error(IRotationTarget target, double angle) =>
        ((IRotationTarget)target.WithAngle(angle)).GetRotationError(beforeEvaluation: true);

    public static bool Accepts(IRotationTarget target, double angle) => Error(target, angle) is null;

    public static void Set(ElementViewModel item, double? angle)
    {
        var target = (IRotationTarget)item.ToElement();
        item.LoadFrom(target.WithAngle(angle ?? (target.Angle + 90) % 360));
    }

    public static int Step(IReadOnlyList<ElementViewModel> items)
    {
        int step = 0;
        if (items.Count == 0) return -1;
        foreach (var item in items)
        {
            if (item.CellOwner is not null || item.ParentElement is not null || SelectionCommands.IsProtected(item) ||
                SelectionEdit.IsBound(item, nameof(IRotationTarget.Angle)) || item.ToElement() is not IRotationTarget target)
            {
                return -1;
            }
            if (!Accepts(target, 180)) return -1;
            if (!Accepts(target, 90)) step = 180;
            else if (!target.SupportsFreeRotation) step = Math.Max(step, 90);
        }
        return step;
    }

    public static bool Apply(IReadOnlyList<ElementViewModel> items, CommandHistory? history, double angle)
    {
        if (!TextRotation.IsSupported(angle) || Step(items) < 0 ||
            items.Any(item => !Accepts((IRotationTarget)item.ToElement(), angle)))
        {
            return false;
        }
        return SelectionEdit.Apply(items, history, "Rotate content", item => Set(item, angle), nameof(IRotationTarget.Angle));
    }
}
