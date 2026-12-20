using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Layout;
using Reporting.Serialization;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Components;

public partial class ReportThemeDialog
{
    [Inject] private IJSRuntime Js { get; set; } = null!;
    [Parameter, EditorRequired] public ReportDefinitionViewModel Report { get; set; } = null!;
    [Parameter] public ReportThemeCatalog? Catalog { get; set; }
    [Parameter] public bool AllowImport { get; set; }
    [Parameter] public EventCallback<ReportTheme?> OnApply { get; set; }
    [Parameter] public EventCallback OnClose { get; set; }

    private ReportDefinition _definition = null!;
    private ReportTheme? _selected;
    private ReportTheme? _imported;
    private IReadOnlyList<StyleUsage> _changes = [];
    private IReadOnlyDictionary<string, Style> _samples = new Dictionary<string, Style>();
    private string? _error;
    private bool _busy;
    private bool _invalid;

    protected override void OnInitialized()
    {
        _definition = Report.Build();
        var current = Report.PreviewTheme;
        if (current is not null && Catalog?.Themes.Contains(current) != true && AllowImport)
        {
            _imported = current;
        }
        Select(current);
    }

    private void Select(ReportTheme? theme)
    {
        _selected = theme;
        _invalid = false;
        _error = null;
        try
        {
            _changes = theme is null ? [] : ReportThemeCatalog.Changes(_definition, theme);
            var styles = theme is null ? _definition.NamedStyles : ReportThemeCatalog.Compose(_definition.NamedStyles, theme);
            var resolver = new NamedStyleResolver(styles);
            _samples = styles.OrderBy(item => item.Key, StringComparer.Ordinal)
                .ToDictionary(item => item.Key, item => resolver.Resolve(item.Value));
        }
        catch (InvalidOperationException)
        {
            _invalid = true;
            _changes = [];
            _samples = new Dictionary<string, Style>();
            _error = T("Check the style inheritance chain.");
        }
    }

    private async Task ImportAsync(InputFileChangeEventArgs args)
    {
        if (!AllowImport || _busy) return;
        _busy = true;
        try
        {
            await using var stream = args.File.OpenReadStream(ReportThemeSerializer.MaxBytes);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer);
            _imported = ReportThemeSerializer.Load(buffer.ToArray());
            Select(_imported);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or JSException)
        {
            _error = T("Invalid theme file. Use a version 1 theme up to 1 MB.");
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task ExportAsync()
    {
        _busy = true;
        _error = null;
        try
        {
            var theme = _selected ?? new ReportTheme("Report", "1", _definition.NamedStyles);
            await Js.InvokeVoidAsync("omniViewer.download", "report.theme.json", "application/json",
                ReportThemeSerializer.Save(theme));
        }
        catch (Exception error) when (error is ArgumentException or InvalidDataException or JSException)
        {
            _error = T("Unable to export this theme. Check style references, images and file size.");
        }
        finally
        {
            _busy = false;
        }
    }
}
