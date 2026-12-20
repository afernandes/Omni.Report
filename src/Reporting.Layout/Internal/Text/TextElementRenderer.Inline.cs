using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Rendering;
using Reporting.Styling;

namespace Reporting.Layout.Internal;

internal sealed partial class TextElementRenderer
{
    internal ReportDrillthrough ResolveDetail(ElementAction action, string target, IReportExpressionContext context)
    {
        var parameters = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var parameter in action.DrillthroughParameters)
        {
            if (!parameter.Omit)
            {
                parameters[parameter.Name] = evaluator.Evaluate(parameter.Value, context);
            }
        }
        return new ReportDrillthrough(target, parameters);
    }

    private T Bound<T>(TextRun run, string path, T fallback, IReportExpressionContext context)
    {
        if (!run.PropertyExpressions.TryGetValue(path, out var expression)) return fallback;
        try
        {
            var raw = evaluator.Evaluate(expression, context);
            if (PropertyPathBinder.TryCoerce(raw, typeof(T), context.Culture, out var value) && value is T typed)
            {
                return typed;
            }
        }
        catch (Exception error) when (error is ExpressionParseException or ExpressionEvaluationException)
        {
            // The literal style remains usable. Dynamic destinations have no fallback.
        }
        return fallback;
    }

    private readonly Dictionary<(string Family, double Size, FontStyle Style, Color Color), TextStyle> _inlineStyles = new();

    private TextStyle ResolveStyle(TextRun run, TextStyle basis, IReportExpressionContext context)
    {
        var font = run.Style?.Font ?? basis.Font;
        if (run.Style is { Font: not null, FontParts: not FontParts.All and not FontParts.None } declaration
            && !declaration.Reset.HasFlag(StyleReset.Font))
        {
            font = new Style(Font: basis.Font).WithFont(font, declaration.FontParts).Font!;
        }
        var size = Bound(run, "Style.Font.Size", font.Size, context);
        var family = Bound(run, "Style.Font.Family", font.Family, context);
        if (string.IsNullOrWhiteSpace(family)) family = font.Family;
        if (size <= 0 || !double.IsFinite(size)) size = font.Size;
        var style = Bound(run, "Style.Font.Style", (font.Style | run.AddStyle) & ~run.RemoveStyle, context);
        var color = Bound(run, "Style.ForeColor", run.Style?.ForeColor ?? basis.ForeColor, context);
        var key = (family, size, style, color);
        if (_inlineStyles.TryGetValue(key, out var cached)) return cached;
        var result = new TextStyle(new Font(family, size, style), color, WordWrap: false);
        if (_inlineStyles.Count < 256) _inlineStyles.Add(key, result);
        return result;
    }

    private static string? Anchor(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : "bm-" + name;

    private InlineNavigation? ResolveNavigation(TextRun run, IReportExpressionContext context)
    {
        var bookmark = Anchor(Bound(run, "Bookmark", run.Bookmark, context));
        if (run.Action is not { } action)
        {
            return bookmark is null ? null : new InlineNavigation(bookmark, null, null, false);
        }
        var target = run.PropertyExpressions.ContainsKey("Action.Target")
            ? Bound<string?>(run, "Action.Target", null, context)
            : action.Kind switch
            {
                ActionKind.Hyperlink when action.Hyperlink is { } url => ResolveText(url, context),
                ActionKind.BookmarkLink => action.BookmarkId,
                ActionKind.DrillthroughReport => action.DrillthroughReportName,
                _ => null
            };
        string? link = null;
        ReportDrillthrough? detail = null;
        if (!string.IsNullOrWhiteSpace(target))
        {
            switch (action.Kind)
            {
                case ActionKind.Hyperlink when ReportLinkPolicy.IsAllowed(target):
                    link = target;
                    break;
                case ActionKind.BookmarkLink:
                    link = "#" + Anchor(target);
                    break;
                case ActionKind.DrillthroughReport:
                    detail = ResolveDetail(action, target, context);
                    break;
            }
        }
        return new InlineNavigation(bookmark, link, detail, true);
    }
}
