using Reporting.Serialization;
using Reporting.Components;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Designer.Blazor.Features.Commands;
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
using Reporting.Output;
using Reporting.Printing;
namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    // ─── Preview ────────────────────────────────────────────────────────────────
    // Preview button, F5 and the Preview command. Ignored while an export runs: preparing again would replace the
    // document the export is reading.
    private async Task OnPreview()
    {
        if (_exportingFormat is null && await FlushCodeAsync())
        {
            _drawer = null;
            await PreviewAsync();
        }
    }

    /// <summary>Paginates the current report for preview. If any report parameter has no cached value and the
    /// user hasn't explicitly skipped prompting, opens the <see cref="ParameterPromptDialog"/>
    /// first; otherwise paginates immediately with the cached values. Returns <see langword="true"/> only when THIS
    /// request prepared the current report — a cancelled prompt, a failure or a tab switch leave whatever preview
    /// existed before, which an export must not mistake for the current document.</summary>
    private async Task<bool> PreviewAsync(bool prompt = false)
    {
        var requestedTab = State.ActiveTab;
        try
        {
            if (Reporting.Parameters.ParameterDependencies.Check(State.Parameters.Select(p => p.ToReportParameter()), T) is { } error)
            {
                _alert = new("Preview failed", error);
                return false;
            }
            foreach (var source in State.DataSources)
            {
                foreach (var binding in source.SqlParameters)
                {
                    if (!string.IsNullOrWhiteSpace(binding.ReportParameter)
                        && !State.Parameters.Any(p => p.Name == binding.ReportParameter))
                    {
                        _alert = new("Preview failed", T("SQL binding {0} in {1} references missing parameter {2}.",
                            binding.SqlName, source.Name, binding.ReportParameter));
                        return false;
                    }
                }
            }

            IReadOnlyDictionary<string, string?>? prompted = null;
            if (State.Parameters.Count > 0 && (prompt || NeedsParameterPrompt()))
            {
                var values = await PromptForParametersAsync();
                if (values is null || !ReferenceEquals(requestedTab, State.ActiveTab))
                {
                    return false; // user cancelled
                }
                _layoutDiagnostics = null;
                prompted = values;
            }

            if (await PaginateAndRenderAsync(prompted) && ReferenceEquals(requestedTab, State.ActiveTab))
            {
                State.IsPreviewing = true;
                if (_problemsOpen) await AnalyzeAsync();
                return true;
            }
            return false;
        }
        catch (Exception ex)
        {
            // A broken expression, data source or host service must reach the author, not just the server's stderr.
            // PaginateAndRenderAsync turns the Designer's own cancellation into `false`; a cancellation that still
            // arrives here came from elsewhere — a data source's timeout — and is a failure like any other.
            var failure = Reporting.Expressions.Scripting.ReportScriptExecutionException.Find(ex);
            _alert = new("Preview failed", ex is Reporting.Expressions.LayoutExpressionValidationException layout
                ? layout.Diagnostic.Format(key => T(key))
                : failure is null ? ex.Message : $"{T(failure.Message)} {failure.Diagnostic}".TrimEnd());
            Reporting.Designer.Blazor.Services.DesignerLog.PreviewFailed(Logger, ex);
            return false;
        }
    }

    private bool NeedsParameterPrompt()
    {
        foreach (var p in State.Parameters)
        {
            // Hidden params are driven by default/query and never prompted, so they don't trigger the
            // dialog (a report whose only params are Hidden must not open an empty, never-closing prompt).
            if (p.Hidden)
            {
                continue;
            }
            if (!_paramValues.ContainsKey(p.Name))
            {
                return true;
            }
        }
        return false;
    }

    private Task<IReadOnlyDictionary<string, string?>?> PromptForParametersAsync()
    {
        _paramPromptTcs = new TaskCompletionSource<IReadOnlyDictionary<string, string?>?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _paramPromptOpen = true;
        StateHasChanged();
        return _paramPromptTcs.Task;
    }

    private void OnParameterPromptConfirmed((IReadOnlyDictionary<string, string?> Values, bool Remember) result)
    {
        _paramPromptOpen = false;
        _layoutDiagnostics = null;
        _paramValues.Clear();
        if (result.Remember)
        {
            foreach (var kv in result.Values)
            {
                _paramValues[kv.Key] = kv.Value;
            }
        }
        _paramPromptTcs?.TrySetResult(result.Values);
    }

    private void OnParameterPromptCancelled()
    {
        _paramPromptOpen = false;
        _paramPromptTcs?.TrySetResult(null);
    }

    /// <summary>Resolves a parameter's available-values domain for the preview prompt — query-driven and
    /// SSRS-style cascading (the values entered so far filter a dependent parameter). Returns the static list
    /// when the parameter isn't query-driven; an empty list when nothing is configured.</summary>
    private async Task<IReadOnlyList<Reporting.Parameters.ParameterValue>> ResolveParameterOptionsAsync(
        DesignerParameter parameter, IReadOnlyDictionary<string, string?> enteredValues)
    {
        var available = parameter.ToReportParameter().AvailableValues;
        if (available is null)
        {
            return Array.Empty<Reporting.Parameters.ParameterValue>();
        }
        var registry = BuildRuntimeRegistry(enteredValues);
        var context = CoerceParameterValues(enteredValues);
        return await Reporting.DataSources.ParameterValueResolver.ResolveAsync(available, registry, context);
    }

    /// <summary>Builds the report definition, materializes runtime data sources (DB-backed
    /// via <see cref="IDesignerDataConnect"/> when available), runs the paginator, and
    /// prepares the shared document for on-demand rendering.</summary>
    private async Task<bool> PaginateAndRenderAsync(IReadOnlyDictionary<string, string?>? prompted = null)
    {
        var previewTab = State.ActiveTab;
        var reportName = State.Report.Name;
        var generation = ++_previewGeneration;
        _previewCancellation?.Cancel();
        using var cancellation = new CancellationTokenSource();
        _previewCancellation = cancellation;
        try
        {
            // Registered before this await so disposal or a newer preview cancels it while the lookup is pending.
            try { _devicePixelRatio = await Js.InvokeAsync<double>("omniDesigner.devicePixelRatio", cancellation.Token); }
            catch (JSException) { }
            catch (InvalidOperationException) { /* pre-render: keep the last known ratio */ }
            cancellation.Token.ThrowIfCancellationRequested();

            var definition = State.BuildDefinition();
            var rendered = await PrepareDefinitionAsync(definition, prompted, cancellation.Token);

            if (!ReferenceEquals(previewTab, State.ActiveTab) || generation != _previewGeneration) { rendered.Dispose(); return false; }
            _previewPrepared?.Dispose();
            _previewPrepared = rendered;
            _previewReportName = reportName;
            _previewDiagnostics = rendered.Diagnostics.Select(d => d.Message).Distinct().ToArray();
            var pages = new Services.PreviewPageCache(rendered);
            pages.SetScale(_devicePixelRatio * _previewZoom / 100.0);
            _previewPages = pages;
            _previewCurrentPage = 0;
            return true;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { return false; }
        finally
        {
            if (ReferenceEquals(_previewCancellation, cancellation))
            {
                _previewCancellation = null;
            }
        }
    }

    private async Task<Reporting.Layout.PreparedReport> PrepareDefinitionAsync(ReportDefinition report,
        IReadOnlyDictionary<string, string?>? prompted, CancellationToken token)
    {
        var registry = BuildRuntimeRegistry(prompted);
        var values = CoerceParameterValues(prompted);
        var children = await ResolvePreviewChildrenAsync(token);
        token.ThrowIfCancellationRequested();
        using var scripts = OpenScriptRun(report, token);
        using var palette = _resources.Palette?.Use();
        return await new Reporting.Layout.ReportPaginator().PrepareAsync(new Reporting.Layout.PaginationRequest
        {
            Definition = report,
            Functions = ActiveFunctions,
            ReportScriptResolver = ScriptResolver(report, scripts),
            Limits = PreviewLimits,
            DataSources = registry,
            Parameters = values,
            SubreportResolver = children
        }, cancellationToken: token);
    }

    /// <summary>Builds the runtime <c>DataSourceRegistry</c> for the preview/export paginator:
    /// DB sources materialized via <see cref="IDesignerDataConnect"/>, then any host-supplied
    /// in-memory <see cref="DesignerState.PreviewDataRegistry"/> merged in (so charts/map/tablix
    /// render in the preview without a live database). DB sources of the same name win.</summary>
    private Reporting.DataSources.DataSourceRegistry BuildRuntimeRegistry(IReadOnlyDictionary<string, string?>? prompted = null)
    {
        var registry = BuildDbBackedRegistry(prompted);
        if (State.PreviewDataRegistry is { } preview)
        {
            foreach (var name in preview.Names)
            {
                if (!registry.TryGet(name, out _) && preview.TryGet(name, out var ds))
                {
                    registry.Register(ds);
                }
            }
        }
        return registry;
    }

    /// <summary>Live DB sources only, materialized via <see cref="IDesignerDataConnect"/> when
    /// registered; in-memory ones are skipped (supplied through the preview registry instead).</summary>
    private Reporting.DataSources.DataSourceRegistry BuildDbBackedRegistry(IReadOnlyDictionary<string, string?>? prompted)
    {
        // Look up the factory components from DI without taking a hard dependency.
        var dataConnectAssembly = Services.GetService(typeof(IDesignerDataConnect));
        if (dataConnectAssembly is null)
        {
            // No live-DB service registered — return an empty registry. Reports built
            // against InMemory sources still render: the host registers the runtime data
            // source themselves before calling OnSaved/OnExportXxx.
            return new Reporting.DataSources.DataSourceRegistry();
        }

        // Reflectively call DesignerDataSourceFactory.BuildRegistry — keeps the Designer
        // package free of a hard reference to DataConnect (which pulls all DB drivers).
        var factoryType = Type.GetType("Reporting.Designer.Blazor.DataConnect.DesignerDataSourceFactory, Reporting.Designer.Blazor.DataConnect", throwOnError: false);
        var secretResolver = Services.GetService(typeof(ISecretResolver));
        if (factoryType is not null)
        {
            var method = factoryType.GetMethod("BuildRegistry");
            if (method is not null)
            {
                var runtimeParams = (IReadOnlyDictionary<string, object?>)CoerceParameterValues(prompted);
                var result = method.Invoke(null, new object?[]
                {
                    State.DataSources,
                    State.Relations,
                    runtimeParams,
                    secretResolver,
                });
                if (result is Reporting.DataSources.DataSourceRegistry reg)
                {
                    return reg;
                }
            }
        }
        return new Reporting.DataSources.DataSourceRegistry();
    }

    /// <summary>Converts the prompt cache (all strings) into a runtime dictionary, coercing
    /// each value to the declared CLR type. Expression defaults are left to the paginator.</summary>
    private Dictionary<string, object?> CoerceParameterValues(IReadOnlyDictionary<string, string?>? prompted = null)
    {
        var input = prompted ?? _paramValues;
        var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var p in State.Parameters)
        {
            var raw = input.TryGetValue(p.Name, out var entered) ? entered : p.DefaultValue;
            if (string.IsNullOrWhiteSpace(raw) && !string.IsNullOrEmpty(p.DefaultValueExpression)) continue;
            dict[p.Name] = p.ParseInput(raw);
        }
        return dict;
    }

    private void RevealSource(string id)
    {
        var item = State.Report.AllElements().FirstOrDefault(e => e.Id == id);
        if (item is null || _exportingFormat is not null) return;
        ClosePreview();
        State.ActiveTab.CodeView = false;
        State.SelectedElement = item;
        _revealSource = id;
    }

    private string? _revealSource;

    private void ClosePreview()
    {
        if (_exportingFormat is not null) return;
        if (!State.IsPreviewing && _previewPrepared is null && _previewCancellation is null) return;
        _previewGeneration++;
        _previewCancellation?.Cancel();
        _previewPages = [];
        _previewPrepared?.Dispose();
        _previewPrepared = null;
        _previewReportName = null;
        _previewCurrentPage = 0;
        State.IsPreviewing = false;
    }

    // Name of the report _previewPrepared was paginated from — the export's file name, whatever tab is active then.
    private string? _previewReportName;
}
