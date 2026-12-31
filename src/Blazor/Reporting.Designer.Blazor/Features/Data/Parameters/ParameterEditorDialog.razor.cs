using System.Collections.ObjectModel;
using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Expressions;
using Reporting.Parameters;

namespace Reporting.Designer.Blazor.Components;

public partial class ParameterEditorDialog
{
    [Parameter, EditorRequired] public ObservableCollection<DesignerParameter> Parameters { get; set; } = [];
    [Parameter] public IReadOnlyList<DesignerDataSource> DataSources { get; set; } = [];
    [Parameter] public DocumentTab? Document { get; set; }
    [Parameter] public ExpressionFunctionRegistry? Functions { get; set; }
    [Parameter] public string Theme { get; set; } = "light";
    [CascadingParameter] private CommandHistory? History { get; set; }

    private enum Section { General, Default, Available }
    private enum DefaultMode { None, Literal, Expression, Both }

    private readonly string _prefix = $"parameter-{Guid.NewGuid():N}";
    private List<ParameterUsage> _uses = [];
    private bool ShowUses => _uses.Count > 0 && (_delete || _original?.Name != _draft.Name.Trim());
    private DesignerParameter? _original;
    private DesignerParameter _draft = new("", DesignerFieldType.Text);
    private List<ParameterChoice> _choices = [];
    private bool _open, _delete, _fx, _query;
    private Section _section;
    private DefaultMode _mode;
    private string? _error;
    private ElementReference _errorRef, _nameRef, _literalRef, _expressionRef;
    private bool _focusError;

    private string Title => _delete ? T("Delete parameter {0}", _draft.Name)
        : _original is null ? T("New parameter") : T("Edit parameter {0}", _original.Name);

    private bool ShowChoices => _section == Section.Available || _draft.Type != DesignerFieldType.Date || _choices.Count > 0 || _query
        || !string.IsNullOrWhiteSpace(_draft.AvailableValuesDataSet);

    private string? LiteralText => !_draft.AllowMultiple && ValidLiteral(_draft)
        ? ParameterValueConverter.Format(_draft.ParseInput(_draft.DefaultValue))
        : _draft.DefaultValue;

    private IEnumerable<string> Parents => Parameters.Where(p => p != _original).Select(p => p.Name)
        .Append(_draft.AvailableValuesDependsOn ?? "").Where(name => name.Length > 0).Distinct();

    private IEnumerable<string> Fields => DataSources
        .Where(source => source.Name == _draft.AvailableValuesDataSet)
        .SelectMany(source => source.Fields.Select(field => field.Name)
            .Concat(source.CalculatedFields.Select(field => field.Name))).Distinct();

    private DesignerParameter[] EarlierParameters =>
        Parameters.TakeWhile(parameter => parameter != _original).ToArray();

    public void Create() => Open(null);
    public void Edit(DesignerParameter parameter) => Open(parameter);
    public void Delete(DesignerParameter parameter) => Open(parameter, delete: true);

    private void Open(DesignerParameter? original, bool delete = false)
    {
        _original = original;
        _uses = original is null ? [] : ParameterUsage.Find(original.Name, Parameters, DataSources, Document, key => T(key));
        _draft = original?.Copy() ?? new DesignerParameter(NextName(), DesignerFieldType.Text);
        _choices = DesignerParameter.ParseValueLines(_draft.AvailableValuesText)
            .Select(choice => new ParameterChoice(choice.Value, choice.Label ?? "")).ToList();
        _query = !string.IsNullOrWhiteSpace(_draft.AvailableValuesDataSet);
        _mode = (_draft.DefaultValue is not null, !string.IsNullOrWhiteSpace(_draft.DefaultValueExpression)) switch
        {
            (true, true) => DefaultMode.Both,
            (true, false) => DefaultMode.Literal,
            (false, true) => DefaultMode.Expression,
            _ => DefaultMode.None
        };
        _error = null;
        _section = Section.General;
        _open = true;
        _delete = delete;
        _fx = false;
        StateHasChanged();
    }

    private string NextName()
    {
        var names = Parameters.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var number = 1;
        while (names.Contains($"Param{number}")) number++;
        return $"Param{number}";
    }

    private void Close()
    {
        _open = _fx = _focusError = false;
        _original = null;
        _uses.Clear();
    }

    private void ApplyExpression(string expression)
    {
        _draft.DefaultValueExpression = expression;
        _fx = false;
    }

    private string? ValidateExpression(string expression) =>
        string.IsNullOrWhiteSpace(expression.TrimStart('=')) ? T("Enter a default expression.")
        : ExpressionValidator.Validate(expression.TrimStart('='), [], EarlierParameters, T,
            formula: true, functions: Functions);

    private void ClearError() => _error = null;

    private void Fail(Section section, string message)
    {
        _section = section;
        _error = message;
        _focusError = true;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusError)
        {
            _focusError = false;
            var target = _section switch
            {
                Section.General => _nameRef,
                Section.Default when _mode == DefaultMode.Literal => _literalRef,
                Section.Default when _mode == DefaultMode.Expression => _expressionRef,
                _ => _errorRef
            };
            await target.FocusAsync();
        }
    }

    private void Apply()
    {
        if (_delete)
        {
            Commit(null);
            return;
        }

        var result = _draft.Copy();
        result.Name = result.Name.Trim();
        if (_original is not null && _original.Name != result.Name)
            result.PromptKey ??= $"Parameters.{_original.Name}.Prompt";
        if (result.Name.Length == 0 || Parameters.Any(p => p != _original &&
            string.Equals(p.Name, result.Name, StringComparison.OrdinalIgnoreCase)))
        {
            Fail(Section.General, T("Enter a unique parameter name."));
            return;
        }

        if (!result.AllowMultiple && result.DefaultValue?.Contains('\n') == true && _mode is DefaultMode.Literal or DefaultMode.Both)
        {
            Fail(Section.General, T("Remove extra defaults before switching to a single value."));
            return;
        }
        if (_mode is DefaultMode.Literal or DefaultMode.Both)
        {
            if (!ValidLiteral(result))
            {
                Fail(Section.Default, T("Enter a value matching the parameter type."));
                return;
            }
        }
        else
        {
            result.DefaultValue = null;
        }

        if (_mode is DefaultMode.Expression or DefaultMode.Both)
        {
            if (ValidateExpression(result.DefaultValueExpression ?? "") is { } error)
            {
                Fail(Section.Default, error);
                return;
            }
        }
        else
        {
            result.DefaultValueExpression = null;
        }

        if (_choices.Any(c => string.IsNullOrWhiteSpace(c.Value) || c.Value.Contains('|')))
        {
            Fail(Section.Available, T("Each value must be non-empty and cannot contain |."));
            return;
        }
        result.AvailableValuesText = _choices.Count == 0 ? null : string.Join("\n",
            _choices.Select(c => string.IsNullOrWhiteSpace(c.Label) ? c.Value : $"{c.Value}|{c.Label}"));
        if (!_query)
        {
            result.AvailableValuesDataSet = result.AvailableValuesValueField = result.AvailableValuesLabelField = null;
            result.AvailableValuesDependsOn = result.AvailableValuesFilterField = null;
        }
        else if (string.IsNullOrWhiteSpace(result.AvailableValuesDataSet)
            || string.IsNullOrWhiteSpace(result.AvailableValuesValueField)
            || string.IsNullOrWhiteSpace(result.AvailableValuesDependsOn) != string.IsNullOrWhiteSpace(result.AvailableValuesFilterField))
        {
            Fail(Section.Available, T("Select a data source and value field. For a cascade, set both parent and filter field."));
            return;
        }
        var proposed = Parameters.Select(p => p == _original ? result : ProjectRename(p)).ToList();
        if (_original is null) proposed.Add(result);
        if (ParameterDependencies.Check(proposed.Select(p => p.ToReportParameter()), T) is { } problem)
        {
            Fail(_query || _choices.Count > 0 ? Section.Available : Section.General, problem);
            return;
        }
        if (ParameterDependencies.CheckFields(result.ToReportParameter().AvailableValues, Fields, T) is { } fieldError)
        {
            Fail(Section.Available, fieldError);
            return;
        }
        Commit(result);

        DesignerParameter ProjectRename(DesignerParameter p)
        {
            if (_original is null || _original.Name == result.Name) return p;
            var copy = p.Copy();
            if (copy.AvailableValuesDependsOn == _original.Name)
                copy.AvailableValuesDependsOn = result.Name;
            if (copy.DefaultValueExpression is { } expression)
                copy.DefaultValueExpression = ParameterReferences.Rename(expression, _original.Name, result.Name);
            return copy;
        }
    }

    private static bool ValidLiteral(DesignerParameter parameter)
    {
        try
        {
            var value = parameter.ParseInput(parameter.DefaultValue);
            return value is not null && (value is not double number || double.IsFinite(number));
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            return false;
        }
    }

    private void Commit(DesignerParameter? result)
    {
        IDesignerCommand command = new ParameterChangeCommand(Parameters, _original, result);
        if (result is not null && _original is not null && result.Name != _original.Name)
        {
            var changes = _uses.Where(use => use.Rename is not null)
                .Select(use => use.Rename!(result.Name)).ToList();
            changes.Add(command);
            command = new CompositeCommand("Rename parameter", changes);
        }
        if (History is null) command.Execute();
        else History.Push(command);
        Close();
    }
}
