using Reporting.Designer.Blazor.Features.Formatting.Colors;
using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Layout.Analysis;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    [Inject] private IEnumerable<IReportAnalyzer> Analyzers { get; set; } = [];
    private IReadOnlyList<ReportIssue> _issues = [];
    private CancellationTokenSource? _analysis;
    private bool _problemsOpen;

    private async Task ToggleProblemsAsync()
    {
        _problemsOpen = !_problemsOpen;
        _analysis?.Cancel();
        if (_problemsOpen) await AnalyzeAsync();
    }

    private Task AnalyzeAsync() => AnalyzeAsync(false);

    private async Task AnalyzeAsync(bool debounce)
    {
        _analysis?.Cancel();
        using var request = new CancellationTokenSource();
        _analysis = request;
        var token = request.Token;
        try
        {
            if (debounce) await Task.Delay(300, token);
            var report = State.BuildDefinition();
            using var fonts = Reporting.Fonts.ReportFonts.Current is null
                ? Reporting.Fonts.ReportFonts.Use(new Reporting.Rendering.Skia.ReportFontBuilder().Build()) : null;
            var results = new List<ReportIssue>();
            foreach (var rule in Analyzers.Prepend(new ReportAnalyzer(key => T(key))))
            {
                token.ThrowIfCancellationRequested();
                results.AddRange(rule.Analyze(report, token));
            }
            foreach (var band in State.Report.Bands)
            {
                foreach (var item in band.Elements)
                {
                    if (TextContrast.Evaluate(State.Report, band, item, _resources?.Palette) is { Low: true } contrast)
                    {
                        results.Add(new("COLOR001", IssueSeverity.Warning, "Appearance",
                            T("Low contrast {0}:1 (recommended {1}:1)", contrast.Ratio.ToString("0.00"), contrast.Minimum),
                            "Check text and background colors.", item.Id, "Style.ForeColor"));
                    }
                }
            }
            foreach (var element in State.Report.AllElements())
            {
                foreach (var error in ElementProblems(element))
                    results.Add(new("EXPR", IssueSeverity.Error, "Expressions", error, "Review the expression and its dependencies.", element.Id, "Expression"));
            }
            if (Reporting.Parameters.ParameterDependencies.Check(report.Parameters, T) is { } invalid)
                results.Add(new("PARAM", IssueSeverity.Error, "Parameters", invalid, "Review parameter dependencies."));
            foreach (var source in State.DataSources)
            {
                foreach (var binding in source.SqlParameters)
                {
                    if (!string.IsNullOrWhiteSpace(binding.ReportParameter) && !State.Parameters.Any(p => p.Name == binding.ReportParameter))
                    {
                        results.Add(new("SQL", IssueSeverity.Error, "Parameters",
                            T("SQL binding {0} in {1} references missing parameter {2}.", binding.SqlName, source.Name, binding.ReportParameter),
                            "Review parameter dependencies."));
                    }
                }
            }
            for (var i = 0; i < report.Scripts.Count; i++)
            {
                var module = report.Scripts[i];
                var provider = ScriptProviders.FirstOrDefault(p => p.LanguageId == module.LanguageId && p.Version == module.Version);
                if (provider is null)
                    results.Add(new("LANG", IssueSeverity.Warning, "Code", "Script provider unavailable.", "Check host registration.", ScriptIndex: i));
                else if (provider.Validate(module.Source) is { } error)
                    results.Add(new("CODE", IssueSeverity.Error, "Code", error.Message, "Check the script.", ScriptIndex: i, Line: error.Line, Column: error.Column));
            }
            if (_preview.Document is { } prepared)
            {
                foreach (var issue in prepared.Diagnostics)
                {
                    if (issue.Code == "AREA002")
                    {
                        if (!results.Any(i => i.Code == "AREA001" && i.ElementId == issue.Feature))
                        {
                            results.Add(new(issue.Code, IssueSeverity.Warning, "Layout", issue.Message,
                                "Review the rendered size and the container angle.", issue.Feature, "Bounds"));
                        }
                        continue;
                    }
                    results.Add(new(issue.Code, IssueSeverity.Warning, issue.Feature, issue.Message, "Review the preview."));
                }
            }
            if (_output.ExportError is not null)
                results.Add(new("EXPORT", IssueSeverity.Error, "Export", _output.ExportError, "Check host registration."));
            token.ThrowIfCancellationRequested();
            _issues = results.Distinct().OrderBy(i => i.Severity).ToArray();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
        catch (Exception error)
        {
            _issues = [new("ANALYSIS", IssueSeverity.Error, "Analysis", error.Message, "Check host registration.")];
        }
        finally
        {
            if (_analysis == request) _analysis = null;
        }
        StateHasChanged();
    }

    private async Task RevealIssueAsync(ReportIssue issue)
    {
        if (issue.ScriptIndex is int script)
        {
            State.ActiveTab.ScriptIndex = script;
            State.ActiveTab.ScriptLine = issue.Line;
            State.ActiveTab.ScriptColumn = issue.Column;
            OpenScripts();
            return;
        }
        if (issue.Origin is "Parameters" or "Data")
        {
            await ShowLayoutAsync();
            if (issue.Origin == "Parameters")
            {
                await OnMenuCommand("report.parameters");
            }
            else
            {
                if (_compact) _drawer = "left";
                else if (_preferences.LeftCollapsed || _maximized) await TogglePanelAsync("left");
                _leftPanel?.ShowDataSources();
            }
            return;
        }
        if (issue.Origin == "Page") { OnOpenPageSetup(); return; }
        if (issue.ElementId is not { } id) return;
        await ShowLayoutAsync();
        RevealSource(id);
        if (_compact) _drawer = "right";
        else if (_preferences.RightCollapsed || _maximized) await TogglePanelAsync("right");
        if (issue.Property is { } path)
        {
            var prefix = (State.SelectedElement?.Name ?? id) + ".";
            _rightPanel?.RevealProperty(path.StartsWith(prefix, StringComparison.Ordinal) ? path[prefix.Length..] : path);
        }
    }

    private Task FixIssueAsync(ReportIssue issue)
    {
        var element = State.Report.AllElements().FirstOrDefault(e => e.Id == issue.ElementId);
        if (element is null || issue.Code != "AREA001" || !_issues.Contains(issue)) return Task.CompletedTask;
        var area = Features.Diagnostics.LayoutIssueFix.TryGetArea(State.Report, element);
        if (area is null ||
            !SelectionEdit.Apply([element], State.History, "Move inside", draft =>
            {
                draft.X = area.FitX(draft.X, draft.Width);
                draft.Y = area.FitY(draft.Y, draft.Height);
            }, "Bounds.X", "Bounds.Y"))
        {
            _alert = new("Layout", T("Check size, locks and expressions before moving."));
        }
        return AnalyzeAsync();
    }
}
