using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Layout;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Components;

public partial class ConditionalRulesDialog : IDisposable
{
    [Parameter] public ElementViewModel? Element { get; set; }
    [Parameter] public BandViewModel? Band { get; set; }
    [Parameter] public IReadOnlyList<string> Operands { get; set; } = [];
    [Parameter, EditorRequired] public ReportDefinitionViewModel Report { get; set; } = null!;
    [Parameter, EditorRequired] public Func<string, string?> Validate { get; set; } = null!;
    [Parameter, EditorRequired] public Func<IReadOnlyList<ConditionalFormat>, int, CancellationToken, Task<ExpressionTestResult>> Test { get; set; } = null!;
    [Parameter] public EventCallback OnClose { get; set; }
    [Parameter] public EventCallback<ConditionalFormatRule> OnFormula { get; set; }
    [CascadingParameter] public CommandHistory? History { get; set; }

    private readonly List<ConditionalFormatRule> _rules = [];
    private int _selected;
    private int _record;
    private ExpressionTestResult? _result;
    private CancellationTokenSource? _pending;
    private string? _error;
    private ConditionalFormatRule? Current => _rules.ElementAtOrDefault(_selected);

    protected override void OnInitialized()
    {
        if (Band is not null)
        {
            foreach (var rule in Band.ConditionalFormats) Insert(ConditionalFormatRule.From(rule));
        }
        else
        {
            foreach (var rule in Element!.ConditionalFormats) Insert(rule.Clone());
        }
        _selected = 0;
    }

    private string RecordLabel(string label)
    {
        var parts = label.Split(" · ", 3);
        return parts.Length == 3 && parts[2].StartsWith("Value = ", StringComparison.Ordinal)
            ? $"{parts[0]} · {T(parts[1])} · {T("Value")} = {parts[2][8..]}" : label;
    }

    private void Insert(ConditionalFormatRule rule)
    {
        _selected = Math.Min(_selected + 1, _rules.Count);
        _rules.Insert(_selected, rule);
        rule.Changed += Invalidate;
        Invalidate();
    }

    private void Remove()
    {
        Current!.Changed -= Invalidate;
        _rules.RemoveAt(_selected);
        _selected = Math.Max(0, Math.Min(_selected, _rules.Count - 1));
        Invalidate();
    }

    private void Move(int offset)
    {
        int next = _selected + offset;
        if (next < 0 || next >= _rules.Count) return;
        (_rules[_selected], _rules[next]) = (_rules[next], _rules[_selected]);
        _selected = next;
        Invalidate();
    }

    private void Invalidate()
    {
        _pending?.Cancel();
        _result = null;
        _error = null;
    }

    private bool CheckRules()
    {
        _error = null;
        for (int i = 0; i < _rules.Count; i++)
        {
            if (_rules[i].Enabled && Validate(_rules[i].Condition) is { } problem)
            {
                _selected = i;
                _error = T("Rule {0}", i + 1) + " · " + problem;
                return false;
            }
        }
        return true;
    }

    private async Task TestAsync(int record)
    {
        if (!CheckRules()) return;
        _pending?.Cancel();
        using var cancellation = new CancellationTokenSource();
        _pending = cancellation;
        try
        {
            var result = await Test(_rules.Select(r => r.ToConditionalFormat()).ToArray(), record, cancellation.Token);
            if (cancellation.IsCancellationRequested) return;
            _record = record;
            _result = result;
            if (result.EffectiveStyle is null) _error = T("No visible record to test.");
        }
        catch (Exception ex)
        {
            if (cancellation.IsCancellationRequested) return;
            _record = 0;
            _result = null;
            _error = ex.Message;
        }
        finally
        {
            if (_pending == cancellation) _pending = null;
        }
    }

    private async Task ApplyAsync()
    {
        if (!CheckRules()) return;
        if (Band is not null)
        {
            var command = new BandRulesCommand(Band, new(_rules.Select(r => r.ToConditionalFormat())));
            if (History is null) command.Execute();
            else History.Push(command);
            await OnClose.InvokeAsync();
            return;
        }
        if (SelectionEdit.Apply([Element!], History, "Edit rules", draft =>
        {
            draft.ConditionalFormats.Clear();
            foreach (var rule in _rules) draft.ConditionalFormats.Add(rule.Clone());
        }, "ConditionalFormats"))
        {
            await OnClose.InvokeAsync();
        }
        else
        {
            _error = T("The selection cannot be edited.");
        }
    }

    public void Dispose()
    {
        _pending?.Cancel();
        foreach (var rule in _rules) rule.Changed -= Invalidate;
    }
}
