using Microsoft.AspNetCore.Components;
using Reporting.Globalization;

namespace Reporting.Designer.Blazor.Components;

public partial class TranslationReviewPanel
{
    [Parameter, EditorRequired] public TranslationReview Review { get; set; } = default!;
    [Parameter] public EventCallback<TranslationCatalog> OnMerge { get; set; }
    [Parameter] public EventCallback OnCancel { get; set; }

    private const int PageSize = 25;
    private readonly HashSet<TranslationDifference> _selected = [];
    private TranslationDifference[] _filtered = [];
    private string _search = "";
    private string _status = "";
    private int _page;
    private int PageCount => Math.Max(1, (_filtered.Length + PageSize - 1) / PageSize);

    protected override void OnInitialized()
    {
        _selected.UnionWith(Review.Rows.Where(row => row.Status == TranslationStatus.New));
        Filter();
    }

    private static string Label(TranslationStatus status) => status switch
    {
        TranslationStatus.New => "New translation",
        TranslationStatus.Changed => "Changed",
        TranslationStatus.Outdated => "Outdated",
        TranslationStatus.Orphaned => "Orphaned",
        TranslationStatus.Invalid => "Invalid",
        TranslationStatus.Missing => "Missing",
        _ => "Unchanged"
    };

    private void Filter()
    {
        _page = 0;
        _filtered = Review.Rows.Where(row =>
            (_status.Length == 0 || row.Status.ToString() == _status) &&
            (Matches(row.Language) || Matches(row.Key) || Matches(row.Original) ||
             Matches(row.CurrentText) || Matches(row.CurrentOriginal) || Matches(row.Text))).ToArray();

        bool Matches(string? value) => value?.Contains(_search, StringComparison.OrdinalIgnoreCase) == true;
    }

    private void Toggle(TranslationDifference row)
    {
        if (row.CanApply && !_selected.Remove(row)) _selected.Add(row);
    }

    private Task Merge() => OnMerge.InvokeAsync(Review.Apply(_selected.Contains));
}
