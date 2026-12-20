using System.Text.RegularExpressions;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.Features.Commands;

/// <summary>Rename the authoring name and references as one transaction. Stable IDs never change.</summary>
internal static class RenameComponent
{
    public static IDesignerCommand? Create(ReportDefinitionViewModel report, ElementViewModel item, string name)
    {
        if (SelectionCommands.IsProtected(item) || name == item.Name || string.IsNullOrWhiteSpace(name)
            || report.AllElements().Any(other => other != item && string.Equals(name, other.Name, StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }
        var edits = new List<IDesignerCommand>
        {
            new ChangePropertyCommand<string?>("Rename component", () => item.Name, value => item.Name = value, name)
        };
        if (string.IsNullOrEmpty(item.Name)) return edits[0];
        var references = new Regex("""'([^']|'')*'|"([^"]|"")*"|(?<prefix>\bReportItems\.)""" +
            Regex.Escape(item.Name) + @"(?![\w])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        void Update(Func<string?> read, Action<string> write)
        {
            if (read() is not { Length: > 0 } expression) return;
            var updated = references.Replace(expression, m => m.Groups["prefix"].Success ? m.Groups["prefix"].Value + name : m.Value);
            if (updated == expression) return;
            edits.Add(new ChangePropertyCommand<string>("Rename reference", () => read()!, write, updated));
        }

        foreach (var band in report.Bands)
        {
            for (int i = 0; i < band.ConditionalFormats.Count; i++)
            {
                int index = i;
                Update(() => band.ConditionalFormats[index].Condition, value => band.SetRuleCondition(index, value));
            }
        }
        foreach (var element in report.AllElements())
        {
            var count = edits.Count;
            if (element.Kind == DesignerElementKind.TextBox) Update(() => element.Expression, value => element.Expression = value);
            foreach (var key in element.PropertyExpressions.Keys)
                Update(() => element.GetPropertyExpression(key), value => element.SetPropertyExpression(key, value));
            foreach (var rule in element.ConditionalFormats)
                Update(() => rule.Condition, value => rule.Condition = value);
            if (element.Kind == DesignerElementKind.Image) Update(() => element.ImageExpression, value => element.ImageExpression = value);
            if (element.TablixIsMatrix && element.CanEditMatrixMeasures)
            {
                for (var i = 0; i < element.MatrixMeasures.Count; i++)
                {
                    var index = i;
                    Update(() => (element.MatrixMeasures[index].Content as TextBoxElement)?.Expression,
                        value => element.SetMatrixMeasure(index, expression: value));
                }
            }
            if (count != edits.Count && SelectionCommands.IsProtected(element)) return null;
        }
        foreach (var band in report.Bands)
        {
            foreach (var key in band.PropertyExpressions.Keys)
                Update(() => band.PropertyExpressions[key], value => band.SetExpression(key, value));
            Update(() => band.GroupExpression, value => band.GroupExpression = value);
            Update(() => band.FilterExpression, value => band.FilterExpression = value);
            foreach (var sort in band.SortExpressions)
                Update(() => sort.Expression, value => sort.Expression = value);
        }
        if (edits.Count > 1 && !Regex.IsMatch(name, @"^[\p{L}_][\w]*$", RegexOptions.CultureInvariant)) return null;
        return new CompositeCommand("Rename component", edits);
    }
}
