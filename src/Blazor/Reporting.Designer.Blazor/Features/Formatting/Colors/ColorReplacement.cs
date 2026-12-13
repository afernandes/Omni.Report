using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Formatting.Colors;

/// <summary>Builds a reversible edit without changing the document during counting.</summary>
internal sealed class ColorReplacement
{
    private readonly List<IDesignerCommand> _commands = [];
    private readonly Dictionary<ColorScope, int> _counts = [];

    internal int Count => _counts.Values.Sum();
    internal int CountFor(ColorScope scope) => _counts.GetValueOrDefault(scope);

    internal void Apply(CommandHistory history)
    {
        if (_commands.Count > 0) history.Push(new CompositeCommand("Replace colors", _commands));
    }

    internal static ColorReplacement Plan(ReportDefinitionViewModel report, Color source, Color destination,
        IReadOnlySet<ColorScope> scopes, bool countOnly = false)
    {
        var plan = new ColorReplacement();
        if (!countOnly && source == destination) return plan;

        void Add<T>(ColorScope scope, Func<T> read, Action<T> write, T value, int matches = 1)
        {
            if (!scopes.Contains(scope) || matches == 0) return;
            if (!countOnly) plan._commands.Add(new ChangePropertyCommand<T>("Replace color", read, write, value));
            plan._counts[scope] = plan.CountFor(scope) + matches;
        }

        void Literal(ColorScope scope, Func<Color?> read, Action<Color?> write)
        {
            if (read() == source) Add<Color?>(scope, read, write, destination);
        }

        Border? ChangeBorder(Border? border, ElementViewModel? owner, out int count)
        {
            var hits = 0;
            BorderSide Change(BorderSide side, string edge)
            {
                if (side.Style == BorderLineStyle.None || side.Color != source ||
                    (owner is not null && SelectionEdit.IsBound(owner, $"Style.Border.{edge}.Color")))
                {
                    return side;
                }
                hits++;
                return side with { Color = destination };
            }
            var result = border is null ? null : new Border(Change(border.Left, "Left"), Change(border.Top, "Top"),
                Change(border.Right, "Right"), Change(border.Bottom, "Bottom"));
            count = hits;
            return result;
        }

        foreach (var band in report.Bands)
        {
            if (!band.PropertyExpressions.ContainsKey("BackgroundColor"))
            {
                Literal(ColorScope.Bands, () => band.BackgroundColor, c => band.BackgroundColor = c);
            }
        }

        foreach (var item in report.AllElements())
        {
            if (SelectionCommands.IsProtected(item)) continue;
            if (!item.IsForeColorInherited && item.ForeColor == source && !SelectionEdit.IsBound(item, "Style.ForeColor"))
                Add(ColorScope.Text, () => item.ForeColor, c => item.ForeColor = c, destination);
            if (!SelectionEdit.IsBound(item, "Style.BackgroundColor"))
                Literal(ColorScope.Backgrounds, () => item.BackgroundColor, c => item.BackgroundColor = c);
            if (!SelectionEdit.IsBound(item, "Style.BackgroundGradientEndColor"))
                Literal(ColorScope.Backgrounds, () => item.BackgroundGradientEndColor, c => item.BackgroundGradientEndColor = c);
            if (!SelectionEdit.IsBound(item, "FillColor"))
            {
                Literal(ColorScope.Backgrounds, () => item.FillColor, c => item.FillColor = c);
            }
            if (item.Border is { } border)
            {
                var changed = ChangeBorder(border, item, out var hits);
                Add(ColorScope.Borders, () => item.Border, b => item.Border = b, changed, hits);
            }
            if (!SelectionEdit.IsBound(item, "Series"))
            {
                foreach (var series in item.ChartSeries)
                    Literal(ColorScope.Charts, () => series.Color, c => series.Color = c);
            }
            if (!SelectionEdit.IsBound(item, "ConditionalFormats"))
            {
                foreach (var rule in item.ConditionalFormats)
                {
                    Literal(ColorScope.Text, () => rule.ForeColor, c => rule.ForeColor = c);
                    Literal(ColorScope.Backgrounds, () => rule.BackgroundColor, c => rule.BackgroundColor = c);
                    Literal(ColorScope.Backgrounds, () => rule.BackgroundGradientEndColor, c => rule.BackgroundGradientEndColor = c);
                }
            }
        }

        if (scopes.Contains(ColorScope.Styles))
        {
            foreach (var name in report.NamedStyleNames)
            {
                var style = report.GetNamedStyle(name);
                var border = ChangeBorder(style.Border, null, out var hits);
                Color? Replace(Color? color)
                {
                    if (color != source) return color;
                    hits++;
                    return destination;
                }
                var changed = style with
                {
                    ForeColor = Replace(style.ForeColor),
                    BackgroundColor = Replace(style.BackgroundColor),
                    BackgroundGradientEndColor = Replace(style.BackgroundGradientEndColor),
                    Border = border
                };
                Add(ColorScope.Styles, () => report.GetNamedStyle(name), s => report.SetNamedStyle(name, s), changed, hits);
            }
        }

        if (report.PageSetup.Watermark is { Text: { } text } mark && text.Color == source)
        {
            Add(ColorScope.Watermark, () => report.PageSetup, setup => report.PageSetup = setup,
                report.PageSetup with { Watermark = mark with { Text = text with { Color = destination } } });
        }
        return plan;
    }
}
