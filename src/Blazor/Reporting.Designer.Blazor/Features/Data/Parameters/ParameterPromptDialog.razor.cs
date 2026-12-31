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
using Reporting.Layout;
namespace Reporting.Designer.Blazor.Components;

public partial class ParameterPromptDialog
{
    private readonly string _inputPrefix = "pp-" + Guid.NewGuid().ToString("N");
    [Parameter] public bool PreviewOnly { get; set; }
    [Parameter] public bool Visible { get; set; }
    [Parameter] public IReadOnlyList<DesignerParameter> Parameters { get; set; } = Array.Empty<DesignerParameter>();
    /// <summary>Per-session cache of previously-entered values, keyed by parameter name.
    /// Pre-populated into the inputs when the dialog opens.</summary>
    [Parameter] public IReadOnlyDictionary<string, string?>? InitialValues { get; set; }
    [Parameter] public EventCallback<(IReadOnlyDictionary<string, string?> Values, bool Remember)> OnConfirmed { get; set; }
    [Parameter] public EventCallback OnCancelled { get; set; }

    /// <summary>Host hook that resolves a parameter's query-driven / cascading domain. Given the parameter and
    /// the values entered so far, returns the available (Value, Label) options. Null = static options only
    /// (e.g. no data connection). Powers SSRS-style dependent parameters (Estado→Cidade) in the preview prompt.</summary>
    [Parameter] public Func<DesignerParameter, IReadOnlyDictionary<string, string?>, Task<IReadOnlyList<Reporting.Parameters.ParameterValue>>>? ResolveOptions { get; set; }

    // RDL Hidden parameters are driven by default/query, not prompted to the user.
    /// <summary>Language selected for report content, independently of the application UI.</summary>
    [Parameter] public Globalization.ReportMessages? Messages { get; set; }

    private IReadOnlyList<DesignerParameter> Prompted => Parameters.Where(p => !p.Hidden).ToList();

    private bool IsMissing(DesignerParameter p)
    {
        try
        {
            return p.ParseInput(_values.GetValueOrDefault(p.Name)) is null && p.Required && !p.Nullable
                && string.IsNullOrWhiteSpace(p.DefaultValueExpression);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            return true;
        }
    }

    private bool HasMissingRequired => _loading || _resolutionFailed || Prompted.Any(IsMissing);
    private bool _loading;
    private bool _resolutionFailed;
    private int _generation;

    private readonly Dictionary<string, string?> _values = new(StringComparer.Ordinal);
    private bool _remember = true;
    private bool _initialized;

    private Dictionary<string, IReadOnlyList<(string Value, string Label)>> _resolvedOptions = new(StringComparer.Ordinal);

    private IReadOnlyList<(string Value, string Label)> OptionsFor(DesignerParameter p) =>
        _resolvedOptions.GetValueOrDefault(p.Name) ?? [];

    protected override async Task OnParametersSetAsync()
    {
        if (!Visible)
        {
            _initialized = false;
            _generation++;
            _resolvedOptions.Clear();
            return;
        }
        if (_initialized) return;
        _initialized = true;
        _values.Clear();
        foreach (var parameter in Parameters)
        {
            _values[parameter.Name] = InitialValues is not null && InitialValues.TryGetValue(parameter.Name, out var prior)
                ? prior : parameter.DefaultValue;
        }
        await RefreshAsync();
    }

    private async Task OnParamValueChanged(string name, string? value)
    {
        if (_resolvedOptions.TryGetValue(name, out var domain) && !string.IsNullOrEmpty(value))
        {
            var allowed = domain.Select(option => option.Value).ToHashSet(StringComparer.Ordinal);
            if (!DesignerParameter.SplitValues(value).All(allowed.Contains)) return;
        }
        _values[name] = value;
        if (_loading || _resolutionFailed || Parameters.Any(p => p.AvailableValuesDependsOn == name))
            await RefreshAsync();
    }

    // Resolve parents first against an isolated draft. Only the newest request may publish its results.
    private async Task RefreshAsync()
    {
        var generation = ++_generation;
        _loading = true;
        _resolutionFailed = false;
        var values = new Dictionary<string, string?>(_values, StringComparer.Ordinal);
        var domains = new Dictionary<string, IReadOnlyList<(string Value, string Label)>>(StringComparer.Ordinal);
        try
        {
            var pending = Prompted.ToList();
            while (pending.Count > 0)
            {
                int index = pending.FindIndex(p => !pending.Any(other => other.Name == p.AvailableValuesDependsOn));
                if (index < 0) throw new InvalidOperationException("Cyclic parameter dependencies.");
                var parameter = pending[index];
                pending.RemoveAt(index);
                bool query = !string.IsNullOrWhiteSpace(parameter.AvailableValuesDataSet);
                if (!query && string.IsNullOrWhiteSpace(parameter.AvailableValuesText)) continue;

                var options = query && ResolveOptions is not null
                    ? await ResolveOptions(parameter, new Dictionary<string, string?>(values, StringComparer.Ordinal))
                    : DesignerParameter.ParseValueLines(parameter.AvailableValuesText);
                if (generation != _generation) return;
                var definition = parameter.ToReportParameter();
                domains[parameter.Name] = options.Select(o =>
                    (o.Value, Messages is null ? o.Label ?? o.Value : definition.OptionLabel(o, Messages))).ToList();
                var allowed = options.Select(o => o.Value).ToHashSet(StringComparer.Ordinal);
                var raw = values[parameter.Name];
                if (parameter.AllowMultiple)
                {
                    var retained = DesignerParameter.SplitValues(raw).Where(allowed.Contains);
                    values[parameter.Name] = string.Join('\n', retained);
                }
                else if (raw is not null && !allowed.Contains(raw))
                {
                    values[parameter.Name] = null;
                }
            }
            _resolvedOptions = domains;
            foreach (var name in domains.Keys) _values[name] = values[name];
        }
        catch (Exception)
        {
            if (generation == _generation) _resolutionFailed = true;
        }
        finally
        {
            if (generation == _generation) _loading = false;
        }
    }

    private async Task OnConfirm()
    {
        if (HasMissingRequired) { return; } // guard: the button is disabled, but never confirm a missing-required state
        await OnConfirmed.InvokeAsync((new Dictionary<string, string?>(_values), _remember));
    }

    private async Task OnCancel()
    {
        await OnCancelled.InvokeAsync();
    }
}
