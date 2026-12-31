using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Output;
using Reporting.Globalization;

namespace Reporting.Designer.Blazor.Components;

public partial class TranslationDialog
{
    [Inject] private IJSRuntime Js { get; set; } = default!;
    [Inject] private IServiceProvider Services { get; set; } = default!;
    private ITranslationWorkbook? _workbook;
    private bool _excel;
    private string ImportCaption => T(_workbook is null ? "Import JSON" : "Import JSON or Excel");
    private string FileTypes => _workbook is null ? ".json,application/json" : ".json,.xlsx";

    protected override void OnInitialized() => _workbook = Services.GetService<ITranslationWorkbook>();

    private TranslationReview? _review;
    private string? _exchangeError;
    private bool _reading;
    private int _fileVersion;

    private async Task Export(string? language)
    {
        _exchangeError = null;
        try
        {
            var catalog = Draft.Catalog();
            string name = $"translations.{language ?? "all"}";
            if (_excel && _workbook is not null)
            {
                var bytes = _workbook.Export(catalog, language);
                await Js.InvokeVoidAsync("omniViewer.download", name + ".xlsx",
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", bytes);
            }
            else
            {
                await Js.InvokeVoidAsync("omniViewer.download", name + ".json", "application/json", catalog.ExportJson(language));
            }
        }
        catch (Exception error) when (error is JSException or InvalidDataException or ArgumentException)
        {
            _exchangeError = "Could not export translations. Check the catalog or export one language at a time.";
        }
    }

    private async Task ReadCatalog(InputFileChangeEventArgs args)
    {
        if (_reading) return;
        bool spreadsheet = false;
        _reading = true;
        _exchangeError = null;
        try
        {
            var file = args.File;
            spreadsheet = file.Name.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase);
            if (spreadsheet ? _workbook is null : !file.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                _exchangeError = "Unsupported translation file type.";
                return;
            }
            if (file.Size > TranslationJson.MaxBytes)
            {
                _exchangeError = "The translation file exceeds 4 MiB.";
                return;
            }
            await using var stream = file.OpenReadStream(TranslationJson.MaxBytes);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer);
            var catalog = Draft.Catalog();
            var bytes = buffer.ToArray();
            _review = spreadsheet ? catalog.ReviewRows(_workbook!.Read(bytes)) : catalog.ReviewJson(bytes);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or JSException)
        {
            _exchangeError = spreadsheet
                ? "Invalid workbook. Use the Translations v1 sheet with text cells, unique keys per language and no formulas."
                : "Invalid translation file. Check the version, languages, keys and duplicate entries.";
        }
        finally
        {
            _reading = false;
            _fileVersion++;
        }
    }

    private void Merge(TranslationCatalog catalog)
    {
        Draft.Merge(catalog);
        _filter = _search = "";
        FilterChanged();
        CloseReview();
    }

    private void CloseReview() => _review = null;
}
