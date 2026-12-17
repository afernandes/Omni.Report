using Microsoft.AspNetCore.Components;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.Components;

public partial class RichTextEditor
{
    internal bool EditingFormula => _editingPath is not null || _editingParameter.HasValue;

    private bool _interactions;
    private string _property = "Style.ForeColor";
    private string? _editingPath;
    private int? _editingParameter;
    private RichAction? Action => _selection.Inline?.Action;

    private string Binding(string path) => _selection.Inline?.Bindings?.GetValueOrDefault(path) ?? "";

    private string PropertyLabel(string path) => T(path switch
    {
        "Style.ForeColor" => "Text color",
        "Style.BackgroundColor" => "Background color",
        "Style.Font.Family" => "Font family",
        "Style.Font.Size" => "Font size",
        "Style.Font.Style" => "Font style",
        "Style.Format" => "Format",
        "Action.Target" => "Action target",
        _ => "Bookmark"
    });

    private Task EditBinding(string path)
    {
        _editingPath = path;
        _editingParameter = null;
        return OnExpression.InvokeAsync(Binding(path));
    }

    private Task SetBinding(string path, string expression) =>
        Command("binding", new { path, expression = expression.Trim() });

    private Task ChangeAction(ChangeEventArgs args)
    {
        var kind = args.Value?.ToString();
        if (string.IsNullOrEmpty(kind) && _property == "Action.Target") _property = "Style.ForeColor";
        return Command("action", string.IsNullOrEmpty(kind) ? null : new RichAction(kind, "", []));
    }

    private Task EditParameter(int index)
    {
        _editingPath = null;
        _editingParameter = index;
        return OnExpression.InvokeAsync(Action!.Parameters[index].Value);
    }

    private Task UpdateParameter(int index, DrillthroughParameter? parameter)
    {
        var action = Action!;
        var items = action.Parameters.ToList();
        if (parameter is null) items.RemoveAt(index);
        else if (index == items.Count) items.Add(parameter);
        else items[index] = parameter;
        return Command("action", action with { Parameters = items.ToArray() });
    }

    private static string? ValidateActions(IEnumerable<RichParagraph> blocks)
    {
        foreach (var run in blocks.SelectMany(p => p.Runs))
        {
            if (run.Style.Action is not { } action) continue;
            if (run.Style.Bindings?.ContainsKey("Action.Target") != true)
            {
                if (string.IsNullOrWhiteSpace(action.Target)) return "Enter an action target or bind an expression.";
                if (action.Kind == nameof(ActionKind.Hyperlink) && !ReportLinkPolicy.IsAllowed(action.Target))
                {
                    return "This hyperlink is not allowed.";
                }
            }
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var parameter in action.Parameters)
            {
                if (parameter.Omit) continue;
                if (string.IsNullOrWhiteSpace(parameter.Name) || !names.Add(parameter.Name) || string.IsNullOrWhiteSpace(parameter.Value))
                {
                    return "Provide unique parameter names and a value expression for each parameter.";
                }
            }
        }
        return null;
    }
}
