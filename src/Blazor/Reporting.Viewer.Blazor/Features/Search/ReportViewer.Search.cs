using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Reporting.Layout;

namespace Reporting.Viewer.Blazor;

public partial class ReportViewer
{
    private ViewerSearchState _search = new();
    private ElementReference _root;
    private bool _revealMatch;
    private bool _focusSearch;
    private bool _returnToPage;
    private double[]? _restoreScroll;
    private bool SearchEnabled => ResolvedOptions.ShowToolbar && ResolvedOptions.ShowSearch && PageCount > 0;

    private bool MapEnabled => ResolvedOptions.ShowToolbar && !ResolvedOptions.UseCompactSectionPicker && _sections.Count > 0;

    private Task OpenMap() => OpenNavigationAsync(ViewerNavigationMode.Sections);
    private Task OpenSearch() => OpenNavigationAsync(ViewerNavigationMode.Search);

    private bool CanOpen(ViewerNavigationMode mode) => mode switch
    {
        ViewerNavigationMode.Sections => MapEnabled,
        ViewerNavigationMode.Pages => ThumbnailsEnabled,
        _ => SearchEnabled
    };

    private async Task OpenNavigationAsync(ViewerNavigationMode mode)
    {
        if (!CanOpen(mode)) return;
        if (!_search.Open)
        {
            var state = _search;
            state.Origin = _currentPageIndex;
            state.OriginSection = _selectedSection;
            try
            {
                state.OriginScroll = await Js.InvokeAsync<double[]?>("omniViewer.readPosition", _readingArea);
            }
            catch (JSDisconnectedException) { return; }
            catch (JSException ex)
            {
                Logger.LogWarning(ex, "Could not capture the reading position.");
            }
            if (_disposed || state != _search || !CanOpen(mode)) return;
        }
        _search.Mode = mode;
        _search.Open = true;
        _revealMatch = _search.ShowingSearch && _search.Current?.PageIndex == _currentPageIndex;
        _search.Reading = false;
        _focusSearch = true;
    }

    private void CloseSearch()
    {
        _search.Cancel();
        _search = new();
        _returnToPage = true;
    }

    private async Task ReturnFromSearch()
    {
        var page = _search.Origin;
        var section = _search.OriginSection;
        var source = _source;
        _restoreScroll = _search.OriginScroll;
        CloseSearch();
        await GoToPageAsync(page);
        if (ReferenceEquals(source, _source) && page == _currentPageIndex) _selectedSection = section;
    }

    private async Task SearchAsync(bool resume)
    {
        if (_source is null || !SearchEnabled || _search.Running) return;
        var state = _search;
        await state.RunAsync(_source, resume, StateHasChanged,
            ex => Logger.LogWarning(ex, "Could not search the active report."));
        if (!_disposed && state == _search && state.ShowingSearch && state is { Started: true, Running: false, Index: -1, Incomplete: false, Failed: false, Matches.Count: > 0 })
        {
            await SelectMatchAsync(0, false);
        }
    }

    private async Task SelectMatchAsync(int index, bool reading = true)
    {
        if ((uint)index >= _search.Matches.Count) return;
        _search.Index = index;
        _search.Reading = reading;
        _revealMatch = true;
        var hit = _search.Matches[index];
        await GoToPageAsync(hit.PageIndex);
        if (ReferenceEquals(hit, _search.Current) && hit.PageIndex == _currentPageIndex)
            SelectSectionForMatch(hit);
    }

    private void SelectSectionForMatch(ReportSearchMatch hit)
    {
        int previous = -1;
        for (int i = 0; i < _sections.Count; i++)
        {
            var section = _sections[i];
            if (section.PageIndex > hit.PageIndex) break;
            if (hit.SectionOccurrenceId is int id && section.OccurrenceId == id)
            {
                _selectedSection = i;
                return;
            }
            if (section.PageIndex < hit.PageIndex || section.Position.Y < hit.Bounds.Y ||
                (section.Position.Y == hit.Bounds.Y && section.Position.X <= hit.Bounds.X))
            {
                previous = i;
            }
        }
        _selectedSection = previous;
    }

    private async Task UpdateSearchAsync()
    {
        if (!_focusSearch && !_revealMatch && !_returnToPage) return;
        bool focus = _focusSearch;
        bool reveal = _revealMatch;
        bool restore = _returnToPage;
        var position = _restoreScroll;
        _restoreScroll = null;
        _focusSearch = _revealMatch = _returnToPage = false;
        try
        {
            await Js.InvokeVoidAsync("omniViewer.updateSearch", _root, focus, reveal, restore, position);
        }
        catch (JSDisconnectedException) { }
        catch (JSException ex)
        {
            Logger.LogWarning(ex, "Could not move focus to the report search target.");
        }
    }
}
