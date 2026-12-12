using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Reporting.Designer.Blazor.ComponentEditing;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    /// <summary>Looks up an authorized child definition in the host's catalog. IDs are never file paths.</summary>
    [Parameter] public Func<string, CancellationToken, Task<ReportDefinition?>>? ResolveSubreportAsync { get; set; }

    private CanvasRegion? _canvasRegion;
    private ComponentEditSession? _componentEdit;
    private ComponentEditorRegistry? _componentEditors;
    private CancellationTokenSource? _childRequest;
    private readonly Dictionary<(string? Id, ElementViewModel? Owner), (DocumentTab Tab, ReportDefinitionViewModel Report)> _childTabs = new();

    private void CloseComponentEditor()
    {
        _componentEdit = null;
        _focusRootPending = true;
    }

    private Task EditSelectionAsync() => State.SelectedElements.Count == 1 && State.SelectedElement is { } element
        ? EditComponentAsync(element) : Task.CompletedTask;

    private async Task EditComponentAsync(ElementViewModel element)
    {
        if (element.IsLocked || State.IsPreviewing || ShowCode || _componentEdit is not null) return;
        State.SelectedElement = element;
        _childRequest?.Cancel();
        var model = element.ToElement();
        _componentEditors ??= Services.GetService<IOptions<ComponentEditorRegistry>>()?.Value ?? new();
        var editor = _componentEditors.Resolve(model);
        if (editor is null)
        {
            if (element.Kind is DesignerElementKind.Label or DesignerElementKind.TextBox)
            {
                if (element.ParentElement is null) _canvasRegion?.BeginInlineEdit(element);
                else await OpenExpressionEditor();
            }
            else
            {
                _rightPanel?.ShowProperties();
            }
            return;
        }

        string? notice = null;
        var parent = State.ActiveTab;
        if (model is SubreportElement child && editor == typeof(SubreportEditorSection))
        {
            if (child.InlineDefinition is not null || !string.IsNullOrWhiteSpace(child.ReportId))
            {
                if (await TryOpenChildAsync(child, parent, element)) return;
                notice = "The child report could not be opened. Check the report ID and the application catalog.";
            }
            else
            {
                notice = "Enter a report ID to link a child report.";
            }
        }
        if (State.ActiveTab == parent && State.SelectedElement == element && !element.IsLocked)
        {
            _componentEdit = new(parent, element, editor, notice);
        }
    }

    private async Task<Func<string, ReportDefinition?>?> ResolvePreviewChildrenAsync(CancellationToken token)
    {
        var resolve = ResolveSubreportAsync;
        if (resolve is null) return null;
        var ids = State.Report.AllElements().Where(item => item.Kind == DesignerElementKind.Subreport)
            .Select(item => item.SubreportReportId).Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal).ToArray();
        var resolved = new Dictionary<string, ReportDefinition?>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            token.ThrowIfCancellationRequested();
            resolved[id] = await resolve(id, token);
        }
        return id => resolved.GetValueOrDefault(id);
    }

    private async Task<bool> TryOpenChildAsync(SubreportElement child, DocumentTab parent, ElementViewModel owner)
    {
        (string? Id, ElementViewModel? Owner) key = child.InlineDefinition is null
            ? (child.ReportId, null) : (null, owner);
        if (_childTabs.TryGetValue(key, out var open) && State.Tabs.Contains(open.Tab) && open.Tab.Report == open.Report)
        {
            State.ActiveTab = open.Tab;
            return true;
        }

        using var request = new CancellationTokenSource();
        _childRequest = request;
        try
        {
            var definition = child.InlineDefinition;
            if (definition is null && ResolveSubreportAsync is not null)
                definition = await ResolveSubreportAsync(child.ReportId!, request.Token);
            if (request.IsCancellationRequested || State.ActiveTab != parent || State.SelectedElement != owner
                || owner.IsLocked || State.IsPreviewing || ShowCode || !Equals(owner.ToElement(), child))
            {
                return true;
            }
            if (definition is null) return false;

            var tab = State.OpenNewDocument(definition.Name);
            try
            {
                State.LoadDefinition(definition);
                _childTabs[key] = (tab, tab.Report);
            }
            catch
            {
                State.CloseTab(tab);
                State.ActiveTab = parent;
                State.SelectedElement = owner;
                throw;
            }
            return true;
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { return true; }
        catch (Exception ex)
        {
            if (request.IsCancellationRequested) return true;
            Reporting.Designer.Blazor.Services.DesignerLog.SubreportOpenFailed(Logger, ex.GetType().Name);
            return false;
        }
        finally
        {
            if (_childRequest == request) _childRequest = null;
        }
    }
}
