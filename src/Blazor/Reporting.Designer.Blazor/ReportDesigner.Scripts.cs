using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Expressions.Scripting;
using Reporting.Geometry;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    [Inject] private IEnumerable<IReportScriptProvider> ScriptProviders { get; set; } = [];
    private ReportCodeWorkspace? _codeEditor;
    private bool ShowCode => State.ActiveTab.CodeView && !State.IsPreviewing;
    private readonly string _viewId = "report-view-" + Guid.NewGuid().ToString("N");
    private string? _expressionDraft;
    private ReportDefinitionViewModel? _expressionOwner;
    private ElementViewModel? _expressionTarget;

    private IReadOnlyList<Reporting.Expressions.ExpressionFunctionExample> _reportFunctions = [];

    private async Task LoadReportFunctionsAsync()
    {
        var result = new List<Reporting.Expressions.ExpressionFunctionExample>();
        var modules = State.Report.Scripts;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        foreach (var provider in ScriptProviders)
        {
            var group = modules.Select((module, index) => (module, index))
                .Where(pair => pair.module.LanguageId == provider.LanguageId && pair.module.Version == provider.Version).ToArray();
            if (group.Length == 0)
            {
                continue;
            }
            try
            {
                var functions = await provider.DescribeFunctionsAsync(group.Select(pair => pair.module.Source).ToArray(), timeout.Token);
                foreach (var function in functions)
                {
                    var location = function.Declaration;
                    result.Add(location is not null && (uint)location.Document < (uint)group.Length
                        ? function with { Declaration = location with { Document = group[location.Document].index } } : function);
                }
            }
            catch (Exception ex)
            {
                Microsoft.Extensions.Logging.LoggerExtensions.LogDebug(Logger, ex, "Report function catalog unavailable for {Language}", provider.LanguageId);
            }
        }
        _reportFunctions = result;
    }

    private IReportScriptRun? OpenScriptRun(ReportDefinition definition, CancellationToken token)
        => definition.Scripts.Count == 0 ? null
            : (Services.GetService(typeof(IReportScriptExecutionHost)) as IReportScriptExecutionHost)?.Open(definition, token);

    private static Func<string, object?[], object?>? ScriptResolver(ReportDefinition definition, IReportScriptRun? run)
        => run is not null ? run.Invoke : definition.Scripts.Count == 0 ? null
            : (_, _) => throw new ReportScriptExecutionException("Report script execution is disabled by the host.");

    private void OpenScripts()
    {
        _drawer = null;
        if (State.IsPreviewing || _previewCancellation is not null) ClosePreview();
        State.ActiveTab.CodeVisited = true;
        State.ActiveTab.CodeView = true;
    }

    private async Task ShowLayoutAsync()
    {
        if (State.IsPreviewing || _previewCancellation is not null) ClosePreview();
        if (!await FlushCodeAsync())
        {
            return;
        }
        State.ActiveTab.CodeView = false;
        if (ReferenceEquals(_expressionOwner, State.Report) && _expressionDraft is not null)
        {
            State.SelectedElement = _expressionTarget;
            await LoadReportFunctionsAsync();
            _expressionEditorOpen = true;
        }
    }

    private Task<bool> FlushCodeAsync() => ShowCode && _codeEditor is { } editor && editor.Tab == State.ActiveTab
        ? editor.FlushAsync() : Task.FromResult(true);

    private async Task GoToScriptAsync((Reporting.Expressions.ScriptFunctionLocation Location, string Draft) target)
    {
        _expressionOwner = State.Report;
        _expressionTarget = State.SelectedElement;
        _expressionDraft = target.Draft;
        _expressionEditorOpen = false;
        OpenScripts();
        var location = target.Location;
        if (_codeEditor is { } editor && editor.Tab == State.ActiveTab)
        {
            await editor.ActivateAsync(location.Document, location.Line, location.Column);
        }
        else
        {
            State.ActiveTab.ScriptIndex = location.Document;
            State.ActiveTab.ScriptLine = location.Line;
            State.ActiveTab.ScriptColumn = location.Column;
        }
    }
}
