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

public partial class ExpressionEditorDialog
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
    private ValidationResult? _validationResult;
    private EvalResult? _evalResult;
    private IReadOnlyList<MonacoCompletionItem> _completions = Array.Empty<MonacoCompletionItem>();
    private readonly HashSet<string> _expandedCategories = new() { "Fields", "Parameters", "Aggregates" };

    private static readonly ExpressionCompiler _compiler = new();
    private static readonly ExpressionEvaluator _evaluator = new();

    private static readonly FunctionEntry[] _aggregates =
    {
        new("Sum",           "Sum(Fields.X)",         "Sums the field values in the current scope."),
        new("Avg",           "Avg(Fields.X)",         "Arithmetic mean of the values."),
        new("Count",         "Count(Fields.X)",       "Counts non-null values."),
        new("Min",           "Min(Fields.X)",         "Smallest field value."),
        new("Max",           "Max(Fields.X)",         "Largest field value."),
        new("RunningTotal",  "RunningTotal(Fields.X)","Running sum across rows."),
        new("RunningValue",  "RunningValue(Fields.X, Sum)","Running aggregate (SSRS): expression, function (Sum/Count/Avg/Min/Max) and scope."),
    };

    private static readonly FunctionEntry[] _math =
    {
        new("Round",   "Round(value, digits)",    "Rounds a value to the specified number of decimal places."),
        new("Floor",   "Floor(value)",            "Rounds down."),
        new("Ceiling", "Ceiling(value)",          "Rounds up."),
        new("Abs",     "Abs(value)",              "Absolute value."),
        new("Pow",     "Pow(base, exp)",          "Raises the base to the specified power."),
        new("Sqrt",    "Sqrt(value)",             "Square root."),
        new("Mod",     "value % divisor",         "Remainder after division."),
    };

    private static readonly FunctionEntry[] _string =
    {
        new("Upper",     "Upper(text)",                       "Converts text to uppercase."),
        new("Lower",     "Lower(text)",                       "Converts text to lowercase."),
        new("Trim",      "Trim(text)",                        "Removes leading and trailing spaces."),
        new("Length",    "Length(text)",                      "Length of a string."),
        new("Substring", "Substring(text, start, length)",    "Extracts a substring."),
        new("Replace",   "Replace(text, old, new)",           "Replaces matching text."),
        new("Concat",    "Concat(a, b)",                      "Joins strings."),
        new("StartsWith","StartsWith(text, prefix)",          "Checks the prefix."),
        new("EndsWith",  "EndsWith(text, suffix)",            "Checks the suffix."),
        new("Contains",  "Contains(text, needle)",            "Checks for a substring."),
    };

    private static readonly FunctionEntry[] _date =
    {
        new("Now",        "Now()",                       "Current date and time."),
        new("Today",      "Today()",                     "Current date without a time."),
        new("Year",       "Year(date)",                  "Extracts the year."),
        new("Month",      "Month(date)",                 "Extracts the month."),
        new("Day",        "Day(date)",                   "Extracts the day."),
        new("Hour",       "Hour(date)",                  "Extracts the hour."),
        new("AddDays",    "AddDays(date, n)",            "Adds n days to a date."),
        new("AddMonths",  "AddMonths(date, n)",          "Adds n months."),
        new("DateDiff",   "DateDiff('day', a, b)",       "Difference between two dates."),
    };

    private static readonly FunctionEntry[] _logical =
    {
        new("IIF",   "IIF(condition, ifTrue, ifFalse)", "Conditional expression."),
        new("If",    "if(condition, a, b)",             "Lowercase alias for IIF."),
        new("IsNull","IsNull(value)",                   "Checks for a null value."),
        new("Coalesce","Coalesce(a, b, c)",             "Returns the first non-null value."),
        new("In",    "In(value, 'a', 'b', 'c')",        "Checks whether a value belongs to the set."),
    };

    private static readonly FunctionEntry[] _conversion =
    {
        new("ToString",  "ToString(value)",       "Converts a value to text."),
        new("ToDecimal", "ToDecimal(value)",      "Converts a value to a decimal."),
        new("ToInt",     "ToInt(value)",          "Converts a value to an integer."),
        new("ToDate",    "ToDate('yyyy-MM-dd')",  "Converts a value to DateTime."),
        new("Format",    "Format(value, 'C')",    "Applies a format string (e.g. C, N, P or a date pattern)."),
    };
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
            _initialSnapshot = InitialExpression ?? string.Empty;
            _value = _initialSnapshot;
            _validationResult = null;
            _evalResult = null;
            _filter = string.Empty;
            _completions = BuildCompletions();
        }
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
                    Label = $"Fields.{f.Name}",
                    Kind = "field",
                    InsertText = $"Fields.{f.Name}",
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
        foreach (var fn in _aggregates.Concat(_math).Concat(_string).Concat(_date).Concat(_logical).Concat(_conversion))
        {
            list.Add(new MonacoCompletionItem
            {
                Label = fn.Insert,
                Kind = "function",
                InsertText = fn.Insert.Replace("(", "(${1:").Replace(")", "})"),
                Snippet = true,
                Detail = fn.Name,
                Documentation = T(fn.Description),
            });
        }
        return list;
    }

    // ─── Catalog rendering ─────────────────────────────────────────────────────
    private (string Name, string Insert, string? Tooltip)[] AllFields()
        => DataSources.SelectMany(ds =>
            ds.Fields.Select(f => ($"Fields.{f.Name}", $"Fields.{f.Name}", (string?)$"{ds.Name} · {f.Type}{(f.Sample is null ? "" : " — " + f.Sample)}"))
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
                }
            }
        }
        builder.CloseElement();
    };

    // ─── Editor interactions ───────────────────────────────────────────────────
    private async void Insert(string token)
    {
        if (_monaco is not null)
        {
            await _monaco.InsertAsync(token);
        }
        _validationResult = null;
    }

    private async void InsertSnippet(string template)
    {
        if (_monaco is not null)
        {
            await _monaco.SetValueAsync(template);
        }
        _validationResult = null;
    }

    private void OnEditorChanged(string value)
    {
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

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(_value))
        {
            _validationResult = new ValidationResult(true, T("Empty expression."));
            return;
        }
        try
        {
            if (_value.Contains('{'))
            {
                int open = _value.Count(c => c == '{');
                int close = _value.Count(c => c == '}');
                if (open != close)
                {
                    _validationResult = new ValidationResult(false, T("Unbalanced braces: {0} opening, {1} closing.", open, close));
                    return;
                }
                _validationResult = new ValidationResult(true, T("Balanced template."));
            }
            else
            {
                _compiler.Compile(_value);
                _validationResult = new ValidationResult(true, T("The expression is syntactically valid."));
            }
        }
        catch (Exception ex)
        {
            _validationResult = new ValidationResult(false, ex.Message);
        }
    }

    private void OnEvaluate()
    {
        // Build a sample context from the first data source's first sample row.
        try
        {
            var ctx = new ReportExpressionContext();
            var row = new Dictionary<string, object?>();
            foreach (var ds in DataSources)
            {
                foreach (var f in ds.Fields)
                {
                    row[f.Name] = SampleValueFor(f);
                }
            }
            ctx.SetCurrentRow(row);
            foreach (var p in Parameters)
            {
                ctx.ParametersStore.Set(p.Name, p.DefaultValue ?? string.Empty);
            }

            if (string.IsNullOrWhiteSpace(_value))
            {
                _evalResult = new EvalResult("(empty)", false);
                return;
            }

            // Templates vs raw expression
            if (_value.Contains('{'))
            {
                var tpl = new TemplateRenderer(_evaluator);
                var output = tpl.Render(_value, ctx);
                _evalResult = new EvalResult(output, false);
            }
            else
            {
                var compiled = _compiler.Compile(_value);
                var raw = _evaluator.Evaluate(_value, ctx);
                _evalResult = new EvalResult(raw?.ToString() ?? "(null)", false);
            }
        }
        catch (Exception ex)
        {
            _evalResult = new EvalResult($"⚠ {ex.Message}", true);
        }
    }

    private static object? SampleValueFor(DesignerField f) => f.Type switch
    {
        DesignerFieldType.Number => 42m,
        DesignerFieldType.Money => 1234.56m,
        DesignerFieldType.Date => DateTimeOffset.UtcNow.UtcDateTime,
        DesignerFieldType.Bool => true,
        _ => f.Sample ?? f.Name,
    };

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
        await OnApplied.InvokeAsync(_value);
    }

    private Task OnCancel() => OnClosed.InvokeAsync();
}
