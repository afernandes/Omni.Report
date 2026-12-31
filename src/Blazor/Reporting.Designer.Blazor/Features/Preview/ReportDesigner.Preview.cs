using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Layout;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    /// <summary>Optional language for preview and exported report content, independent of the UI.</summary>
    [Microsoft.AspNetCore.Components.Parameter]
    public Globalization.ReportLanguage? ContentLanguage { get; set; }

    private IReadOnlyList<DesignerParameter>? _promptParameters;
    private Globalization.ReportMessages? _promptMessages;

    // ─── Preview ────────────────────────────────────────────────────────────────
    // Preview button, F5 and the Preview command. Blocked while exporting or printing because preparing again would replace the
    // document in use.
    private async Task OnPreview()
    {
        if (!_output.IsBusy)
            await PreviewAsync();
    }

    private async Task OnPreviewParameters()
    {
        if (!_output.IsBusy)
            await PreviewAsync(prompt: true);
    }

    // Print and export must only consume the document published by this request.
    private async Task<PreparedReport?> PreviewAsync(bool prompt = false)
    {
        try
        {
            var document = await _preview.GenerateAsync(token => PreparePreviewAsync(prompt, token));
            if (document is null || !ReferenceEquals(document, _preview.Document)) return null;
            State.IsPreviewing = true;
            if (_problemsOpen) await AnalyzeAsync();
            return ReferenceEquals(document, _preview.Document) ? document : null;
        }
        catch (Exception ex)
        {
            // Provider timeouts on the current request are failures, not Designer cancellations.
            var failure = Reporting.Expressions.Scripting.ReportScriptExecutionException.Find(ex);
            _alert = new("Preview failed", ex is Reporting.Expressions.LayoutExpressionValidationException layout
                ? layout.Diagnostic.Format(key => T(key))
                : failure is null ? ex.Message : $"{T(failure.Message)} {failure.Diagnostic}".TrimEnd());
            Reporting.Designer.Blazor.Services.DesignerLog.PreviewFailed(Logger, ex);
            return null;
        }
    }

    private async Task<(PreparedReport Document, double PixelRatio)?> PreparePreviewAsync(
        bool prompt, CancellationToken token)
    {
        if (!await FlushCodeAsync()) return null;
        token.ThrowIfCancellationRequested();
        _drawer = null;
        if (Reporting.Parameters.ParameterDependencies.Check(State.Parameters.Select(p => p.ToReportParameter()), T) is { } error)
        {
            _alert = new("Preview failed", error);
            return null;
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
                    return null;
                }
            }
        }

        var language = PreviewContentLanguage?.ForExecution();
        IReadOnlyDictionary<string, string?>? prompted = null;
        if (State.Parameters.Count > 0 && (prompt || NeedsParameterPrompt()))
        {
            var messages = _promptMessages = language?.Bind(PreviewDefinition().Translations);
            _promptParameters = State.Parameters.Select(parameter =>
            {
                var copy = parameter.Copy();
                if (messages is not null)
                {
                    var localized = copy.ToReportParameter().Localize(messages);
                    copy.Prompt = localized.Prompt;
                    copy.Description = localized.Description;
                    copy.ValidationMessage = localized.ValidationMessage;
                }
                return copy;
            }).ToArray();
            var response = _preview.PromptAsync();
            StateHasChanged();
            prompted = await response;
            if (prompted is null) return null;
            token.ThrowIfCancellationRequested();
            _layoutDiagnostics = null;
        }

        var ratio = _preview.PixelRatio;
        try { ratio = await Js.InvokeAsync<double>("omniDesigner.devicePixelRatio", token); }
        catch (JSException) { }
        catch (InvalidOperationException) { /* Prerendering: retain the last known density. */ }
        token.ThrowIfCancellationRequested();

        var definition = PreviewDefinition();
        var values = CoerceParameterValues(prompted);
        var document = await PrepareDefinitionAsync(definition, prompted, token, language);
        if (!token.IsCancellationRequested)
        {
            _analysisDocument = document;
            _excelAnalysis = null;
            if (definition.Analysis is not null && ResolveExcelAnalysis is not null)
            {
                try { _excelAnalysis = ResolveExcelAnalysis(definition, values); }
                catch (Exception failure)
                {
                    Reporting.Designer.Blazor.Services.DesignerLog.ExportFailed(Logger, "xlsx", failure);
                }
            }
        }
        return (document, ratio);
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

    private void OnParameterPromptConfirmed(
        (IReadOnlyDictionary<string, string?> Values, bool Remember) result, CancellationToken token)
    {
        if (_preview.PromptToken != token) return;
        _layoutDiagnostics = null;
        _paramValues.Clear();
        if (result.Remember)
        {
            foreach (var kv in result.Values)
            {
                _paramValues[kv.Key] = kv.Value;
            }
        }
        _preview.CompletePrompt(result.Values);
    }

    /// <summary>Resolves a parameter's available-values domain for the preview prompt — query-driven and
    /// SSRS-style cascading (the values entered so far filter a dependent parameter). Returns the static list
    /// when the parameter isn't query-driven; an empty list when nothing is configured.</summary>
    private async Task<IReadOnlyList<Reporting.Parameters.ParameterValue>> ResolveParameterOptionsAsync(
        DesignerParameter parameter, IReadOnlyDictionary<string, string?> enteredValues, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var available = parameter.ToReportParameter().AvailableValues;
        if (available is null)
        {
            return Array.Empty<Reporting.Parameters.ParameterValue>();
        }
        var registry = BuildRuntimeRegistry(enteredValues);
        var context = CoerceParameterValues(enteredValues);
        return await Reporting.DataSources.ParameterValueResolver.ResolveAsync(available, registry, context, token);
    }

    private async Task<Reporting.Layout.PreparedReport> PrepareDefinitionAsync(ReportDefinition report,
        IReadOnlyDictionary<string, string?>? prompted, CancellationToken token,
        Globalization.ReportLanguage? language, IEnumerable<DesignerDataSource>? draftSources = null, Features.Creation.WizardPreviewRequest? preview = null)
    {
        var registry = BuildRuntimeRegistry(prompted, draftSources);
        if (preview is not null)
        {
            if (preview.RequiredSources.Any(name => !registry.TryGet(name, out _)))
                throw new Features.Creation.PreviewSourceUnavailableException();
            registry = preview.Session.Wrap(registry);
        }
        var values = CoerceParameterValues(prompted);
        var children = await ResolvePreviewChildrenAsync(token);
        token.ThrowIfCancellationRequested();
        using var scripts = OpenScriptRun(report, token);
        using var palette = _resources.Palette?.Use();
        // Release transient native font resources after pagination instead of retaining them for the circuit.
        await using var scope = Services.CreateAsyncScope();
        return await new Reporting.Layout.ReportPaginator().PrepareAsync(new Reporting.Layout.PaginationRequest
        {
            DigitalLink = Services.GetService(typeof(Reporting.Barcode.Gs1.Gs1DigitalLink)) as Reporting.Barcode.Gs1.Gs1DigitalLink,
            Definition = report,
            Language = language,
            Measurer = scope.ServiceProvider.GetService<Rendering.ITextMeasurer>(),
            Functions = ActiveFunctions,
            ScriptRun = scripts,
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
    private Reporting.DataSources.DataSourceRegistry BuildRuntimeRegistry(IReadOnlyDictionary<string, string?>? prompted = null,
        IEnumerable<DesignerDataSource>? draftSources = null)
    {
        var registry = BuildDbBackedRegistry(prompted, draftSources);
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
        registry.Catalog = Services.GetService<Reporting.DataSources.SourceCatalog>();
        return registry.Resolve((draftSources ?? State.DataSources).Select(source => source.ToDefinition()),
            CoerceParameterValues(prompted));
    }

    private Reporting.DataSources.DataSourceRegistry BuildDbBackedRegistry(IReadOnlyDictionary<string, string?>? prompted,
        IEnumerable<DesignerDataSource>? draftSources)
        => Services.GetService<IDesignerDataConnect>()?.BuildRegistry(
            (draftSources ?? State.DataSources).Where(source => source.Binding is null),
            State.Relations, CoerceParameterValues(prompted)) ?? new();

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
        if (item is null || _output.IsBusy) return;
        ClosePreview();
        State.ActiveTab.CodeView = false;
        State.SelectedElement = item;
        _revealSource = id;
    }

    private string? _revealSource;

    private void ClosePreview()
    {
        if (_output.IsBusy) return;
        ResetExcel();
        _preview.Reset();
        State.IsPreviewing = false;
    }
}
