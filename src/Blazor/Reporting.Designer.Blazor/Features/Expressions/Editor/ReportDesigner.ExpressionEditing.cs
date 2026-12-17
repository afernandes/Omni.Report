using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private bool _expressionEditorOpen;

    // When set, the expression editor edits a per-property binding (PropertyExpressions[path]) instead of
    // the element's primary Text/Expression — this is what the metadata grid's "fx" buttons target.
    private BandViewModel? _bindingBand;
    private string? _bindingPath;
    private int? _measureIndex;

    private async Task OpenInlineExpression(string draft)
    {
        await OpenExpressionEditor();
        _expressionDraft = draft;
    }

    private async Task OpenExpressionEditor(string? bindingPath = null)
    {
        _expressionDraft = null;
        _expressionOwner = null;
        _measureIndex = null;
        _bindingBand = null;
        if (_componentEdit is null && bindingPath is null && PropertyTarget is { Content.IsFormatted: true } target &&
            target.CellOwner is null)
        {
            await EditComponentAsync(target);
            return;
        }
        _bindingPath = bindingPath;
        await LoadReportFunctionsAsync();
        _expressionEditorOpen = true;
    }

    private async Task OpenBandExpression(string path)
    {
        await OpenExpressionEditor(path);
        _bindingBand = _bandPropsEditing;
    }

    private string CurrentEditedExpression()
    {
        if (_bindingBand is not null && _bindingPath is not null)
            return _bindingBand.PropertyExpressions.GetValueOrDefault(_bindingPath) ?? string.Empty;
        if ((_componentEdit?.Draft ?? PropertyTarget) is not { } el)
        {
            return string.Empty;
        }
        if (_measureIndex is int index) return ((TextBoxElement)el.MatrixMeasures[index].Content!).Expression;
        if (_bindingPath is null && el.Kind == DesignerElementKind.Label) return el.Text;
        return _bindingPath is not null
            ? el.GetPropertyExpression(_bindingPath) ?? string.Empty
            : el.Expression;
    }

    private async Task OnExpressionApplied(string expression)
    {
        _expressionDraft = null;
        _expressionOwner = null;
        if (_componentEdit?.Editor == typeof(RichTextEditor) && _richEditor is not null)
        {
            await _richEditor.ApplyFieldAsync(expression);
        }
        else if (_bindingBand is { } band && _bindingPath is { } bandPath)
        {
            State.History.Push(new ChangePropertyCommand<string?>("Edit band expression",
                () => band.PropertyExpressions.GetValueOrDefault(bandPath),
                value => band.SetExpression(bandPath, value), expression));
        }
        else if (_componentEdit is { } session)
        {
            var draft = session.Draft;
            if (_measureIndex is int measure) draft.SetMatrixMeasure(measure, expression: expression);
            else if (_bindingPath is { } binding) draft.SetPropertyExpression(binding, expression);
            else draft.Expression = expression;
        }
        else if (ActiveGrid is { Targets.Count: > 0 } grid)
        {
            Features.Formatting.SelectionEdit.Apply(grid.Targets, State.History, "Edit cell expression", item =>
            {
                if (_bindingPath is { } path) item.SetPropertyExpression(path, expression);
                else if (item.Kind == DesignerElementKind.Label) item.Text = expression;
                else if (item.Kind == DesignerElementKind.TextBox) item.Expression = expression;
            });
        }
        else if (State.SelectedElements.Count > 1 && _bindingPath is { } commonPath)
        {
            Features.Formatting.SelectionEdit.Apply(State.SelectedElements, State.History, "Edit selection expression",
                item => item.SetPropertyExpression(commonPath, expression));
        }
        else if (State.SelectedElement is { } el)
        {
            var path = _bindingPath;
            if (_measureIndex is int index)
            {
                State.History.Push(new ChangePropertyCommand<string>("Edit measure expression",
                    () => ((TextBoxElement)el.MatrixMeasures[index].Content!).Expression,
                    value => el.SetMatrixMeasure(index, expression: value), expression));
            }
            else if (path is not null)
            {
                State.History.Push(new ChangePropertyCommand<string?>("Edit expression", () => el.GetPropertyExpression(path), value => el.SetPropertyExpression(path, value), expression));
            }
            else if (el.Kind == DesignerElementKind.Label)
            {
                State.History.Push(new ChangePropertyCommand<string>("Edit text", () => el.Text, value => el.Text = value, expression));
            }
            else
            {
                State.History.Push(new ChangePropertyCommand<string>("Edit expression", () => el.Expression, value => el.Expression = value, expression));
            }
        }
        _bindingBand = null;
        _bindingPath = null;
        _measureIndex = null;
        _expressionEditorOpen = false;
    }
}
