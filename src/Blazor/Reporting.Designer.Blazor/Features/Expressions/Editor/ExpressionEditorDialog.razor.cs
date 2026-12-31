using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Reporting;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Styling;
using Reporting.Designer.Blazor;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.Icons;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Printing;
using Reporting.Expressions;
namespace Reporting.Designer.Blazor.Components;

public partial class ExpressionEditorDialog : IDisposable
{
    [Parameter] public bool Visible { get; set; }
    [Parameter] public string InitialExpression { get; set; } = string.Empty;
    [Parameter] public IReadOnlyList<DesignerDataSource> DataSources { get; set; } = Array.Empty<DesignerDataSource>();
    [Parameter] public IReadOnlyList<DesignerParameter> Parameters { get; set; } = Array.Empty<DesignerParameter>();
    [Parameter] public string Theme { get; set; } = "light";
    [Parameter] public EventCallback<string> OnApplied { get; set; }
    [Parameter] public EventCallback OnClosed { get; set; }

    private MonacoEditor? _monaco;
    private readonly string _monacoId = "expr-monaco-" + Guid.NewGuid().ToString("n")[..8];
    private string _value = string.Empty;
    private string _initialSnapshot = string.Empty;
    private string _filter = string.Empty;
    private bool _wasVisible;
    private string _part = "Editor";
    private ValidationResult? _validationResult;
    private EvalResult? _evalResult;
    private IReadOnlyList<MonacoCompletionItem> _completions = Array.Empty<MonacoCompletionItem>();
    private readonly HashSet<string> _expandedCategories = new() { "Fields", "Parameters", "Aggregates" };

    /// <summary>Application functions available to expressions in this configuration.</summary>
    [Parameter] public ExpressionFunctionRegistry? Functions { get; set; }
    /// <summary>Data source for unqualified field references in this band.</summary>
    [Parameter] public string? CurrentSource { get; set; }
    /// <summary>Whether the edited property requires a raw formula.</summary>
    [Parameter] public bool MatrixValue { get; set; }
    [Parameter] public bool IsFormula { get; set; }

    /// <summary>Whether the target displays literal text rather than a formula.</summary>
    [Parameter] public bool LiteralText { get; set; }

    [Parameter] public EventCallback<(ScriptFunctionLocation Location, string Draft)> OnGoToDefinition { get; set; }

    private async Task GoToDefinitionAsync(ScriptFunctionLocation location)
    {
        string draft = _monaco is null ? _value : await _monaco.GetValueAsync() ?? _value;
        await OnGoToDefinition.InvokeAsync((location, draft));
    }

    [Parameter] public IReadOnlyList<ExpressionFunctionExample> ReportFunctions { get; set; } = [];

    [Parameter] public bool PageContextOnly { get; set; }

    private static readonly ExpressionFunctionExample[] PageValues =
    [
        new("Page", "Page.Number", "Page.Number", "Page.Number", "Page number"),
        new("Page", "Page.Total", "Page.Total", "Page.Total", "Total pages")
    ];

    [CascadingParameter] private DesignerState? Session { get; set; }

    private IEnumerable<ExpressionFunctionExample> MessageSuggestions()
    {
        if (Session is null) yield break;
        foreach (var (key, original) in Session.Report.Messages.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            string call = TranslationDialog.Example(key, original);
            yield return new("Report messages", $"Tr · {key}", call, call, "Translates a message with numbered arguments.");
        }
    }

    private IEnumerable<ExpressionFunctionExample> Suggestions => PageContextOnly ? PageValues :
        ExpressionFunctionCatalog.BuiltIns.Concat(MessageSuggestions()).Concat(Functions?.Functions.Select(f =>
            new ExpressionFunctionExample(f.Category, "Code." + f.Name, f.Signature, f.InsertText, f.Description)) ?? [])
            .Concat(ReportFunctions.DistinctBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                .Where(f => Functions?.Functions.Any(host =>
                    string.Equals("Code." + host.Name, f.Name, StringComparison.OrdinalIgnoreCase)) != true));

    private static readonly OperatorEntry[] _operators =
    {
        new("+",   "+",   "Addition"),
        new("−",   "-",   "Subtraction"),
        new("×",   "*",   "Multiplication"),
        new("÷",   "/",   "Division"),
        new("%",   "%",   "Remainder"),
        new("=",   "==",  "Equal"),
        new("≠",   "!=",  "Not equal"),
        new("<",   "<",   "Less than"),
        new("≤",   "<=",  "Less than or equal to"),
        new(">",   ">",   "Greater than"),
        new("≥",   ">=",  "Greater than or equal to"),
        new("AND", " AND ", "Logical AND"),
        new("OR",  " OR ",  "Logical OR"),
        new("NOT", "!",     "Negation"),
        new("( )", "()",    "Parentheses"),
        new("[ ]", "[]",    "Brackets"),
    };
    private static readonly SnippetEntry[] PageSnippets =
    [
        new("First page", "Page.Number = 1", "Page.Number = 1", "First page"),
        new("Even pages", "Page.Number % 2 = 0", "Page.Number % 2 = 0", "Even pages"),
        new("Page X of Y", "Concat(Page.Number, ' / ', Page.Total)", "Concat(Page.Number, ' / ', Page.Total)", "Page number"),
        new("Conditional expression", "IIf(Page.Number = 1, 'A', 'B')", "IIf(Page.Number = 1, 'A', 'B')", "Choose a value based on a condition.")
    ];

    private static readonly SnippetEntry[] _snippets =
    {
        new("Grand total (sum in footer)",
            "{Sum(Fields.Total):C}",
            "{Sum(Fields.Total):C}",
            "Sum of all records formatted as currency."),
        new("Group subtotal",
            "{Sum(Fields.Total, 'Group'):C}",
            "{Sum(Fields.Total, 'Group'):C}",
            "Sum of the current group."),
        new("Running total by row",
            "{RunningTotal(Fields.Total):C}",
            "{RunningTotal(Fields.Total):C}",
            "Running balance for statements."),
        new("Page X of Y",
            "Page {PageNumber} of {TotalPages}",
            "Page {PageNumber} of {TotalPages}",
            "Page numbering in the footer."),
        new("Conditional expression",
            "{IIF(Fields.Total > 1000, 'High', 'Low')}",
            "{IIF(Fields.Total > 1000, 'High', 'Low')}",
            "Choose a value based on a condition."),
        new("Total with taxes (Brazilian Law 12.741)",
            "Tax: {Sum(Fields.Total) * 0.18:C}",
            "{Sum(Fields.Total) * 0.18:C}",
            "Approximate tax calculation."),
        new("Issue date (Brazilian format)",
            "Issued on {Now():dd/MM/yyyy HH:mm}",
            "{Now():dd/MM/yyyy HH:mm}",
            "Brazilian date and time format."),
        new("Uppercase name",
            "{Upper(Fields.Customer)}",
            "{Upper(Fields.Customer)}",
            "Converts the text to uppercase."),
        new("Combine fields",
            "{Concat(Fields.City, ' / ', Fields.State)}",
            "{Concat(Fields.City, ' / ', Fields.State)}",
            "Joins two fields with a separator."),
    };

    // ─── Lifecycle ─────────────────────────────────────────────────────────────
    protected override void OnParametersSet()
    {
        // Rising-edge only — only initialize when the dialog OPENS so user input
        // isn't wiped by parent re-renders during typing.
        if (Visible && !_wasVisible)
        {
            _part = "Editor";
            if (PageContextOnly) _expandedCategories.Add("Page");
            _initialSnapshot = InitialExpression ?? string.Empty;
            _value = _initialSnapshot;
            _validationResult = null;
            _evalResult = null;
            _recordIndex = 0;
            _filter = string.Empty;
            _completions = BuildCompletions();
        }
        if (!Visible && _wasVisible) CancelTest();
        _wasVisible = Visible;
    }

    private IReadOnlyList<MonacoCompletionItem> BuildCompletions()
    {
        var list = new List<MonacoCompletionItem>();
        foreach (var ds in DataSources)
        {
            foreach (var f in ds.Fields)
            {
                list.Add(new MonacoCompletionItem
                {
                    Label = FieldName(ds, f),
                    Kind = "field",
                    InsertText = FieldName(ds, f),
                    Detail = $"{T(DesignerFieldTypeLabel.Of(f.Type))} · {ds.Name}",
                    Documentation = f.Sample is null ? null : T("Sample: {0}", f.Sample),
                });
            }
        }
        foreach (var p in Parameters)
        {
            list.Add(new MonacoCompletionItem
            {
                Label = $"Parameters.{p.Name}",
                Kind = "parameter",
                InsertText = $"Parameters.{p.Name}",
                Detail = T("{0} · default: {1}", T(DesignerFieldTypeLabel.Of(p.Type)), p.DefaultValue ?? "—"),
            });
        }
        foreach (var fn in Suggestions)
        {
            list.Add(new MonacoCompletionItem
            {
                Label = fn.Name,
                Kind = PageContextOnly ? "parameter" : "function",
                InsertText = fn.Example,
                Detail = fn.Signature,
                Documentation = T(fn.Description),
            });
        }
        return list;
    }

    // ─── Catalog rendering ─────────────────────────────────────────────────────
    private string FieldName(DesignerDataSource source, DesignerField field)
        => source.Name != CurrentSource && DataSources.Count(ds => ds.Fields.Any(f => f.Name == field.Name)) > 1
            ? $"Fields.{source.Name}.{field.Name}" : $"Fields.{field.Name}";

    private (string Name, string Insert, string? Tooltip)[] AllFields()
        => DataSources.SelectMany(ds =>
            ds.Fields.Select(f => (FieldName(ds, f), FieldName(ds, f), (string?)$"{ds.Name} · {f.Type}{(f.Sample is null ? "" : " — " + f.Sample)}"))
        ).ToArray();

    private (string Name, string Insert, string? Tooltip)[] AllParameters()
        => Parameters.Select(p =>
            ($"Parameters.{p.Name}", $"Parameters.{p.Name}", (string?)T("{0} · default: {1}", T(DesignerFieldTypeLabel.Of(p.Type)), p.DefaultValue ?? "—"))
        ).ToArray();

    private RenderFragment RenderCategory(
        string category,
        (string Name, string Insert, string? Tooltip)[] items,
        bool defaultExpanded,
        string kind) => builder =>
    {
        // When filtering, force-expand every category so matches are visible.
        var expanded = !string.IsNullOrEmpty(_filter) || _expandedCategories.Contains(category);

        var filtered = string.IsNullOrEmpty(_filter)
            ? items
            : items.Where(i => i.Name.Contains(_filter, StringComparison.OrdinalIgnoreCase)).ToArray();

        if (!string.IsNullOrEmpty(_filter) && filtered.Length == 0)
        {
            return;
        }
        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "class", "expr-category");
        {
            // Header
            builder.OpenElement(2, "button");
            builder.AddAttribute(3, "type", "button");
            builder.AddAttribute(4, "style", "display:grid;grid-template-columns:14px 1fr auto;align-items:center;gap:4px;width:100%;text-align:left;padding:6px 8px;background:transparent;border:0;cursor:pointer;font-size:11px;font-weight:600;color:var(--text-tertiary);letter-spacing:var(--tracked);text-transform:uppercase;");
            builder.AddAttribute(5, "onclick", Microsoft.AspNetCore.Components.EventCallback.Factory.Create(
                this, () =>
                {
                    if (_expandedCategories.Contains(category))
                    {
                        _expandedCategories.Remove(category);
                    }
                    else
                    {
                        _expandedCategories.Add(category);
                    }
                }));
            // Each of the 3 grid columns needs its OWN element. The chevron + name were adjacent text
            // nodes that merged into a SINGLE grid item (crammed into the 14px column, overflowing on top
            // of the count). Wrap each so they land in their own column.
            builder.OpenElement(6, "span");
            builder.AddContent(7, expanded ? "▾" : "▸");
            builder.CloseElement();

            builder.OpenElement(8, "span");
            builder.AddAttribute(9, "style", "overflow:hidden;text-overflow:ellipsis;white-space:nowrap;");
            builder.AddContent(10, T(category));
            builder.CloseElement();

            builder.OpenElement(11, "span");
            builder.AddAttribute(12, "style", "font-family:var(--font-mono);font-size:10px;color:var(--text-tertiary);text-transform:none;letter-spacing:0;");
            builder.AddContent(13, filtered.Length.ToString());
            builder.CloseElement();

            builder.CloseElement(); // button

            // Items
            if (expanded)
            {
                foreach (var item in filtered)
                {
                    builder.OpenElement(14, "button");
                    builder.AddAttribute(15, "type", "button");
                    builder.AddAttribute(16, "title", item.Tooltip ?? string.Empty);
                    var colorVar = kind == "field" ? "var(--data-bound)"
                                  : kind == "parameter" ? "var(--syn-number)"
                                  : "var(--syn-function)";
                    builder.AddAttribute(17, "style",
                        $"display:block;width:100%;text-align:left;padding:3px 22px;font-family:var(--font-mono);font-size:11px;border:0;background:transparent;cursor:pointer;color:{colorVar};line-height:1.5;");
                    var insert = item.Insert;
                    builder.AddAttribute(18, "onclick", Microsoft.AspNetCore.Components.EventCallback.Factory.Create(
                        this, () => Insert(insert)));
                    builder.AddContent(19, item.Name);
                    builder.CloseElement();
                    var declaration = ReportFunctions.FirstOrDefault(f => f.Category == category && f.Name == item.Name)?.Declaration;
                    if (declaration is not null && OnGoToDefinition.HasDelegate)
                    {
                        builder.OpenElement(20, "button");
                        builder.AddAttribute(21, "type", "button");
                        builder.AddAttribute(22, "class", "function-definition");
                        builder.AddAttribute(23, "onclick", EventCallback.Factory.Create(this, () => GoToDefinitionAsync(declaration)));
                        builder.AddContent(24, T("Go to definition"));
                        builder.CloseElement();
                    }
                }
            }
        }
        builder.CloseElement();
    };

    // ─── Editor interactions ───────────────────────────────────────────────────
    private async Task Insert(string token)
    {
        _part = "Editor";
        if (_monaco is not null)
        {
            await _monaco.InsertAsync(token);
        }
        _validationResult = null;
    }

    private async Task InsertSnippet(string template)
    {
        _part = "Editor";
        if (_monaco is not null)
        {
            await _monaco.SetValueAsync(template);
        }
        _validationResult = null;
    }

    private void OnEditorChanged(string value)
    {
        if (_value == value) return;
        _recordIndex = 0;
        CancelTest();
        _value = value;
        if (_validationResult is not null)
        {
            _validationResult = null;
        }
        if (_evalResult is not null)
        {
            _evalResult = null;
        }
    }

    /// <summary>Evaluates the draft in a selected occurrence of the band.</summary>
    [Parameter] public Func<string, int, CancellationToken, Task<Reporting.Layout.ExpressionTestResult>>? TestExpression { get; set; }
    /// <summary>Validates a draft property binding against the report's layout dependencies.</summary>
    [Parameter] public Func<string, string?>? ValidateBinding { get; set; }
    private CancellationTokenSource? _testCancellation;
    private Reporting.Layout.ExpressionTestResult? _testResult;
    private int _recordIndex;

    private async Task ReadEditorAsync()
    {
        if (_monaco is not null && await _monaco.GetValueAsync() is { } live) _value = live;
    }

    private async Task OnValidate()
    {
        await ReadEditorAsync();
        var error = ValidateBinding?.Invoke(_value) ??
            (LiteralText ? null : ExpressionValidator.Validate(_value, DataSources, Parameters, T, IsFormula, CurrentSource, Functions, MatrixValue));
        _validationResult = new(error is null, error ?? T("The expression is syntactically valid."));
    }

    private async Task OnEvaluate()
    {
        CancelTest();
        var cancellation = new CancellationTokenSource();
        _testCancellation = cancellation;
        try
        {
            await OnValidate();
            if (cancellation.IsCancellationRequested || _validationResult?.IsValid != true || TestExpression is null) return;
            var result = await TestExpression(_value, _recordIndex, cancellation.Token);
            if (cancellation.IsCancellationRequested) return;
            _testResult = result;
            var display = result.EmptyRegion || result.Records.Count == 0 ? T("No matching records.")
                : result.Value ?? T("(null)");
            _evalResult = new(display, false);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Reporting.Layout.ExpressionSourceReadException ex)
        {
            if (!cancellation.IsCancellationRequested) _evalResult = new(T("Could not read source '{0}'.", ex.SourceName), true);
        }
        catch (Exception ex)
        {
            var failure = Reporting.Expressions.Scripting.ReportScriptExecutionException.Find(ex);
            if (!cancellation.IsCancellationRequested)
            {
                var message = ex is Reporting.Expressions.LayoutExpressionValidationException layout
                    ? layout.Diagnostic.Format(key => T(key))
                    : failure is null ? ex.Message : $"{T(failure.Message)} {failure.Diagnostic}".TrimEnd();
                _evalResult = new(message, true);
            }
        }
        finally
        {
            if (ReferenceEquals(_testCancellation, cancellation)) _testCancellation = null;
            cancellation.Dispose();
        }
    }

    private Task SelectRecord(ChangeEventArgs args)
    {
        _recordIndex = int.Parse(args.Value!.ToString()!, System.Globalization.CultureInfo.InvariantCulture);
        return OnEvaluate();
    }

    private void CancelTest()
    {
        _testCancellation?.Cancel();
        _testCancellation = null;
        _testResult = null;
        _evalResult = null;
    }

    /// <summary>Cancels outstanding evaluations when the editor is disposed.</summary>
    public void Dispose() => CancelTest();

    private async Task OnApply()
    {
        if (_monaco is not null)
        {
            var live = await _monaco.GetValueAsync();
            if (live is not null)
            {
                _value = live;
            }
        }
        if (ValidateBinding?.Invoke(_value) is { } error)
        {
            _validationResult = new(false, error);
            return;
        }
        await OnApplied.InvokeAsync(_value);
    }

    private Task OnCancel() => OnClosed.InvokeAsync();
}
