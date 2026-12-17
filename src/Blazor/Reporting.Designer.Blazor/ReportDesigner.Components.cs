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

    private RichTextEditor? _richEditor;
    private CanvasRegion? _canvasRegion;
    private ComponentEditSession? _componentEdit;
    private ComponentEditorRegistry? _componentEditors;

    private void CloseComponentEditor()
    {
        _richEditor = null;
        _componentEdit = null;
        _focusRootPending = true;
    }

    private Task EditSelectionAsync() => State.SelectedElements.Count == 1 && State.SelectedElement is { } element
        ? EditComponentAsync(element) : Task.CompletedTask;

    private async Task EditComponentAsync(ElementViewModel element)
    {
        if (element.IsLocked || State.IsPreviewing || ShowCode || _componentEdit is not null) return;
        State.SelectedElement = element;
        _documents.Children.CancelResolution();
        var model = element.ToElement();
        _componentEditors ??= Services.GetService<IOptions<ComponentEditorRegistry>>()?.Value ?? new();
        var editor = _componentEditors.Resolve(model);
        if (editor is null && model is TextBoxElement)
        {
            _componentEdit = new(State.ActiveTab, element, typeof(RichTextEditor), null);
            return;
        }
        if (editor is null)
        {
            if (element.Kind == DesignerElementKind.Label)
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
                try
                {
                    if (await _documents.Children.TryOpenAsync(child, element, ResolveSubreportAsync)) return;
                }
                catch (Exception error)
                {
                    Reporting.Designer.Blazor.Services.DesignerLog.SubreportOpenFailed(Logger, error.GetType().Name);
                }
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
}
