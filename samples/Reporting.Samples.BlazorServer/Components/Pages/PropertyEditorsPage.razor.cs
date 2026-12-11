using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Samples.PropertyEditors;

namespace Reporting.Samples.BlazorServer.Components.Pages;

public partial class PropertyEditorsPage
{
    private DeliveryWindow _window = new();
    private readonly CommandHistory _history = new();
    private readonly DesignerParameter[] _parameters = [new("CutoffDate", DesignerFieldType.Date, null)];
    private string? _path;
    private string CurrentExpression => _path is null ? string.Empty : _window.PropertyExpressions.GetValueOrDefault(_path) ?? string.Empty;

    private void Commit(ReportElement model)
    {
        if (model != _window)
            _history.Push(new ChangePropertyCommand<DeliveryWindow>("Edit delivery window", () => _window, value => _window = value, (DeliveryWindow)model));
    }

    private void Undo() => _history.Undo();
    private void Redo() => _history.Redo();
    private void EditExpression(string path) => _path = path;
    private void CloseExpression() => _path = null;

    private void ApplyExpression(string expression)
    {
        if (_path is null) return;
        var bindings = _window.PropertyExpressions.ToDictionary();
        if (string.IsNullOrWhiteSpace(expression)) bindings.Remove(_path);
        else bindings[_path] = expression;
        Commit(_window with { PropertyExpressions = new(bindings) });
        CloseExpression();
    }
}
