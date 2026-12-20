using Reporting.Styling;

namespace Reporting.Layout.Internal;

internal static class RuleDiagnostics
{
    internal static void Record(Dictionary<string, int> winners, Style style, int index)
    {
        void Add(string name, bool present)
        {
            if (present) winners[name] = index;
        }

        foreach (var part in Enum.GetValues<FontParts>())
        {
            if (part is FontParts.All or FontParts.None) continue;
            Add($"Font.{part}", style.Reset.HasFlag(StyleReset.Font) ||
                style.Font is not null && style.FontParts.HasFlag(part));
        }
        foreach (var edge in Enum.GetValues<BorderEdges>())
        {
            if (edge is BorderEdges.All or BorderEdges.None) continue;
            Add($"Border.{edge}", style.Reset.HasFlag(StyleReset.Border) ||
                style.Border is not null && style.BorderEdges.HasFlag(edge));
        }
        Add(nameof(Style.ForeColor), style.ForeColor is not null || style.Reset.HasFlag(StyleReset.ForeColor));
        Add(nameof(Style.BackgroundColor), style.BackgroundColor is not null || style.Reset.HasFlag(StyleReset.BackgroundColor));
        if (style.BackgroundGradient != BackgroundGradientType.None)
        {
            winners[nameof(Style.BackgroundGradient)] = index;
        }
        else if (style.BackgroundColor is not null || style.Reset.HasFlag(StyleReset.BackgroundColor))
        {
            winners.Remove(nameof(Style.BackgroundGradient));
        }
        Add(nameof(Style.BackgroundImage), style.BackgroundImage is not null || style.Reset.HasFlag(StyleReset.BackgroundImage));
        Add(nameof(Style.Format), style.Format is not null || style.Reset.HasFlag(StyleReset.Format));
        Add(nameof(Style.Padding), style.Padding is not null || style.Reset.HasFlag(StyleReset.Padding));
        Add(nameof(Style.HorizontalAlignment), style.LocalHorizontalAlignment.HasValue);
        Add(nameof(Style.VerticalAlignment), style.LocalVerticalAlignment.HasValue);
        Add(nameof(Style.WordWrap), style.LocalWordWrap.HasValue);
    }
}
