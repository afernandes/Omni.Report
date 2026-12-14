using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.Features.Documents;

/// <summary>Named children share a tab by catalog ID. Inline children belong to the embedding element.</summary>
internal sealed class SubreportTabs(DesignerState state, DocumentNavigation navigation)
{
    private readonly Dictionary<(string? Id, ElementViewModel? Owner),
        (DocumentTab Tab, ReportDefinitionViewModel Report)> _tabs = new();
    private CancellationToken? _resolving;

    public void CancelResolution()
    {
        if (_resolving is { IsCancellationRequested: false }) navigation.Cancel();
    }

    public void Prune()
    {
        foreach (var (key, child) in _tabs)
        {
            if (!state.Tabs.Contains(child.Tab) || child.Tab.Report != child.Report
                || key.Owner is not null && !state.Tabs.Any(tab => tab.Report.AllElements().Contains(key.Owner)))
            {
                _tabs.Remove(key);
            }
        }
    }

    public async Task<bool> TryOpenAsync(SubreportElement child, ElementViewModel owner,
        Func<string, CancellationToken, Task<ReportDefinition?>>? resolve)
    {
        (string? Id, ElementViewModel? Owner) key = child.InlineDefinition is null
            ? (child.ReportId, null) : (null, owner);
        var handled = true;
        await navigation.RunAsync(async token =>
        {
            _resolving = token;
            try
            {
                Prune();
                if (_tabs.TryGetValue(key, out var open))
                {
                    if (open.Tab != state.ActiveTab && await navigation.LeaveAsync(token))
                        navigation.Activate(open.Tab, token);
                    return;
                }

                var definition = child.InlineDefinition;
                if (definition is null && resolve is not null)
                    definition = await resolve(child.ReportId!, token);
                token.ThrowIfCancellationRequested();
                if (!CanOpen()) return;
                if (definition is null)
                {
                    handled = false;
                    return;
                }

                if (!await navigation.LeaveAsync(token) || !CanOpen()) return;
                var tab = state.PrepareTab(definition);
                navigation.Open(tab, token);
                _tabs[key] = (tab, tab.Report);
            }
            finally
            {
                if (_resolving == token) _resolving = null;
            }
        });
        return handled;

        bool CanOpen() => state.SelectedElement == owner && !owner.IsLocked
            && !state.IsPreviewing && !state.ActiveTab.CodeView && Equals(owner.ToElement(), child);
    }
}
